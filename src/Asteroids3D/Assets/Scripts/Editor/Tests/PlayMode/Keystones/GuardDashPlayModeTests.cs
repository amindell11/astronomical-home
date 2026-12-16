using System.Collections;
using System.Collections.Generic;
using Combat;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Mods;
using Ships.Status;
using Ships.Keystones.Tells;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class GuardDashPlayModeTests : PlayModeWorldFixture
    {
        private const string VanguardPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string MissilePrefabPath = "Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab";
        private const string LaserPrefabPath = "Assets/Prefabs/Weapons/Projectiles/Laser.prefab";
        private const string RipostePath = "Assets/Settings/Ships/Keystones/Mods/Riposte.asset";
        private const string ShockCounterPath = "Assets/Settings/Ships/Keystones/Mods/ShockCounter.asset";
        private const string DoubleDashPath = "Assets/Settings/Ships/Keystones/Mods/DoubleDash.asset";
        private const string IonBlastPath = "Assets/Prefabs/Weapons/Projectiles/IonBlast.prefab";
        private const string IonFieldPath = "Assets/Prefabs/Weapons/Projectiles/IonStaticField.prefab";
        private const string WavePath = "Assets/Prefabs/Weapons/Projectiles/ConcussionWave.prefab";
        private const string HarpoonPath = "Assets/Prefabs/Weapons/Harpoons.prefab";
        private const string MissilesPath = "Assets/Prefabs/Weapons/Missiles.prefab";
        private const string RippersPath = "Assets/Prefabs/Weapons/Rippers.prefab";
        private const string BehaviourPath = "Assets/Settings/Weapons/Mods/Behaviours/";
        private const float TargetAlong = 4f;
        private const int MaxSteps = 60;

        private static readonly Vector3 WorldAim = GamePlane.PlaneDirToWorld(Vector2.up);

        private readonly List<GameObject> spawned = new();
        private readonly List<Ship> extras = new();
        private readonly List<IonBlast> blasts = new();
        private readonly List<IonStaticField> fields = new();
        private readonly List<ConcussionWave> waves = new();
        private Ship ship;
        private Ship rival;

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public global::Ships.Registry.ShipId Id => global::Ships.Registry.ShipId.Invalid;
        }

        public override void TearDown()
        {
            foreach (var blast in blasts)
                if (blast && blast.gameObject.activeSelf) blast.ReturnToPoolImmediate();
            foreach (var field in fields)
                if (field && field.gameObject.activeSelf) field.ReturnToPoolImmediate();
            foreach (var wave in waves)
                if (wave && wave.gameObject.activeSelf) wave.ReturnToPoolImmediate();
            blasts.Clear();
            fields.Clear();
            waves.Clear();
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            foreach (var extra in extras)
                ShipTestFactory.DestroyShip(extra);
            extras.Clear();
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(rival);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator MissileAfterTheWindow_AppliesFully()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var applied = new List<AppliedDamage>();
            ship.Damage.OnDamaged += applied.Add;

            yield return Dash();
            while (guard.Guarding)
                yield return new WaitForFixedUpdate();
            Hold();
            var health = ship.Damage.Health.CurrentValue;
            var missile = LaunchMissileAtShip();
            var direct = missile.Damage;

            for (var i = 0; i < MaxSteps && applied.Count == 0 && missile; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            Assert.That(applied, Is.Not.Empty, "the detonation reached the ship");
            Assert.That(health - ship.Damage.Health.CurrentValue, Is.EqualTo(direct).Within(0.01f),
                "the direct hit lands in full, past the shield");
        }

        [UnityTest]
        public IEnumerator Riposte_FiresABlockedShotBackDownItsLine_IntoTheShooter_WithItsDamage([Values] bool held)
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            if (held) guard.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(RipostePath) });
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), WorldAim * (TargetAlong + 20f), GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            var struck = new List<AppliedDamage>();
            rival.Damage.OnDamaged += struck.Add;

            yield return Dash();
            Hold();
            const float amount = 15f;
            var hull = WorldAim * (TargetAlong + 1f);
            ship.Damage.TakeDamage(new DamageInfo(amount, DamageKind.Laser, rival.Id, 0.1f, -WorldAim * 60f, hull));
            Assert.That(guard.Ripostes, Is.EqualTo(held ? 1 : 0), "only Riposte fires the blocked shot back");
            if (held)
            {
                Laser riposte = null;
                Projectiles.ForEachLive(live => { var shot = live as Laser; if (shot) riposte = shot; });
                Assert.That(riposte.Tint.HasValue, "the returned shot wears the Riposte tint");
            }

            for (var i = 0; i < MaxSteps && struck.Count == 0; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            if (!held)
            {
                Assert.That(struck, Is.Empty, "without Riposte the block is the end of the shot");
                yield break;
            }
            Assert.That(struck, Has.Count.EqualTo(1), "the reflected shot flies back into its shooter");
            Assert.That(struck[0].Info.AttackerId, Is.EqualTo(ship.Id), "as the Vanguard's own shot");
            Assert.That(struck[0].Info.Amount, Is.EqualTo(amount).Within(1e-3f), "carrying the blocked damage");
        }

        [UnityTest]
        public IEnumerator ShockCounter_ShovesAndBlastsShotsOncePerDash_OnlyWhileHeld([Values] bool held)
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var keys = new List<BehaviourMod> { TestAssets.Load<KeystoneMod>(DoubleDashPath) };
            if (held) keys.Add(TestAssets.Load<KeystoneMod>(ShockCounterPath));
            guard.Behaviours.Set(keys);
            ship.Movement.enabled = false;
            var center = GamePlane.WorldPointOnPlane(ship.Rigidbody.worldCenterOfMass);
            var outward = GamePlane.Right;
            var shotAway = GamePlane.Forward;
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), center + outward * 8f, GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            rival.Movement.enabled = false;
            rival.Rigidbody.linearDamping = 0f;
            rival.Rigidbody.linearVelocity = Vector3.zero;
            var laser = SpawnIncomingLaser(center + shotAway * 4f, -shotAway);
            var missile = SpawnIncomingMissile(center + shotAway * 6f, -shotAway);
            Physics.SyncTransforms();

            var discharges = 0;
            guard.ShockCountered += (at, radius) =>
            {
                discharges++;
                Assert.That(Vector3.Distance(at, center), Is.LessThan(0.1f));
                Assert.That(radius, Is.GreaterThan(8f), "wide enough to reach the rival");
            };
            var hit = new DamageInfo(10f, DamageKind.Laser, rival.Id, 0.1f, -outward * 60f, center);
            var kin = ship.Kinematics;
            var dt = Time.fixedDeltaTime;
            guard.Step(in kin, 1f, dt, out _);
            ship.Damage.TakeDamage(in hit);
            ship.Damage.TakeDamage(in hit);

            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 1 : 0));
            Assert.That(discharges, Is.EqualTo(held ? 1 : 0), "repeated blocked hits do not discharge twice");
            Assert.That(rival.Status.Has(StatusEffect.WeaponsJammed), Is.False);
            Assert.That(guard.ShockDeflectedShots, Is.EqualTo(held ? 2 : 0));
            if (held)
            {
                Assert.That(Vector3.Dot(laser.GetComponent<Rigidbody>().linearVelocity.normalized, shotAway), Is.GreaterThan(0.9f),
                    "the laser flies outward");
                Assert.That(laser.Shooter, Is.SameAs(ship), "the laser is now Vanguard's");
                Assert.That(laser.Tint.HasValue, Is.True);
                Assert.That(missile.Dead, Is.True);
                Assert.That(Vector3.Dot(missile.GetComponent<Rigidbody>().linearVelocity.normalized, shotAway), Is.GreaterThan(0.9f),
                    "the missile is swatted outward");
            }
            else
            {
                Assert.That(Vector3.Dot(laser.GetComponent<Rigidbody>().linearVelocity.normalized, shotAway), Is.LessThan(-0.9f));
                Assert.That(laser.Shooter, Is.SameAs(rival));
                Assert.That(laser.Tint.HasValue, Is.False);
                Assert.That(missile.Dead, Is.False);
            }

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var shove = Vector3.Dot(rival.Rigidbody.linearVelocity, outward);
            if (held) Assert.That(shove, Is.GreaterThan(0.1f));
            else Assert.That(shove, Is.EqualTo(0f).Within(0.01f));

            rival.Rigidbody.position = center + outward * 8f;
            rival.Rigidbody.linearVelocity = Vector3.zero;
            rival.Status.Clear();
            Physics.SyncTransforms();
            guard.Step(in kin, 0f, dt, out _);
            guard.Step(in kin, 1f, dt, out _);
            Assert.That(guard.Activations, Is.EqualTo(2), "Double dash opens a distinct activation");
            ship.Damage.TakeDamage(in hit);
            ship.Damage.TakeDamage(in hit);
            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 2 : 0));
            Assert.That(discharges, Is.EqualTo(held ? 2 : 0));
            Assert.That(rival.Status.Has(StatusEffect.WeaponsJammed), Is.False);
            Assert.That(guard.ShockDeflectedShots, Is.EqualTo(held ? 2 : 0), "spent shots are not blasted twice");

            var tell = guard.GetComponent<ShockCounterTell>();
            Assert.That(tell, Is.Not.Null);
            tell.ApplyPresentation(false);
            guard.ResetKeystone();
            Assert.That(guard.ShockCounters, Is.Zero);
            Assert.That(guard.ShockDeflectedShots, Is.Zero);
            guard.Step(in kin, 1f, dt, out _);
            ship.Damage.TakeDamage(in hit);
            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 1 : 0), "presentation-off and reset don't suppress gameplay");
            Assert.That(guard.ShockDeflectedShots, Is.Zero, "spent shots stay spent after reset");
        }

        [UnityTest]
        public IEnumerator TheHullFlashes_ExactlyWhileTheGuardIsUp()
        {
            yield return SpawnVanguard();
            yield return null;
            Assert.That(HullFlash(), Is.Not.Empty.And.All.Zero, "no flash before the dash");

            yield return Dash();
            yield return null;
            yield return null;
            var guard = (GuardDash)ship.Keystone;
            Assert.That(guard.Guarding, Is.True);
            while (guard.Guarding)
            {
                Assert.That(HullFlash(), Is.All.Positive, "every hull surface flashes while hits are dropped");
                yield return null;
            }

            yield return new WaitForSeconds(guard.GetComponent<KeystoneFlash>().Release);
            yield return null;
            yield return null;
            Assert.That(HullFlash(), Is.All.Zero, "the flash never outlasts the guard and its fade");
        }

        private float[] HullFlash()
        {
            var surfaces = ship.VisualRig.Silhouette;
            var flash = new float[surfaces.Count];
            var block = new MaterialPropertyBlock();
            for (var i = 0; i < flash.Length; i++)
            {
                surfaces[i].GetPropertyBlock(block);
                flash[i] = block.GetFloat(DamageFlash);
            }
            return flash;
        }

        public enum EffectSource { IonBlast, IonStaticField, Harpoon, EmpWarhead, ConcussionWave, SuppressingRippers }

        // Shield bash is left out: it stuns without asking the guard.
        [UnityTest]
        public IEnumerator NothingSticksToAGuardingShip([Values] EffectSource source)
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            var stopped = 0;
            ship.Damage.OnBlocked += _ => stopped++;
            ship.Damage.OnEffectBlocked += () => stopped++;
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;
            var keepFiring = Send(source);

            while (guard.Guarding)
            {
                keepFiring?.Invoke();
                yield return new WaitForFixedUpdate();
                if (!guard.Guarding) break;
                AssertUntouched("while the guard is up");
                Assert.That(ship.Damage.Health.CurrentValue, Is.EqualTo(health));
                Assert.That(ship.Damage.Shield.CurrentValue, Is.EqualTo(shield));
            }
            Assert.That(stopped, Is.GreaterThanOrEqualTo(source == EffectSource.SuppressingRippers ? 5 : 1),
                "test premise: it reached the ship inside the window");

            if (source == EffectSource.IonStaticField)
            {
                for (var i = 0; i < 5 && !ship.Status.Has(StatusEffect.Stalled); i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(ship.Status.Has(StatusEffect.Stalled), Is.True, "a field the ship still stands in catches it once the guard drops");
                Assert.That(ship.Status.Has(StatusEffect.Exposed), Is.True);
                yield break;
            }

            if (source == EffectSource.IonBlast)
                Assert.That(blasts[0].gameObject.activeSelf, Is.True, "test premise: the front outlasts the guard");
            for (var i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
                AssertUntouched("by what the guard already met");
            }
        }

        private void AssertUntouched(string when)
        {
            foreach (StatusEffect effect in System.Enum.GetValues(typeof(StatusEffect)))
                Assert.That(ship.Status.Has(effect), Is.False, $"{effect} {when}");
            Assert.That(ship.Status.ThrustScale, Is.EqualTo(1f), $"dragged {when}");
            Assert.That(ship.LiveTethers, Is.Empty, $"hooked {when}");
            Assert.That(ship.Rigidbody.linearVelocity.magnitude, Is.LessThan(0.25f), $"shoved {when}");
        }

        private System.Action Send(EffectSource source)
        {
            LockAt(WorldAim * TargetAlong);
            var hull = ship.Rigidbody.position;
            switch (source)
            {
                case EffectSource.IonBlast:
                    BeginBlast(hull + GamePlane.Right * 2f);
                    return null;
                case EffectSource.IonStaticField:
                    BeginField(hull);
                    return null;
                case EffectSource.Harpoon:
                    var harpoons = MountHarpoons(SpawnExtra(1, Vector3.zero, GamePlane.Rotation));
                    var aim = harpoons.FireOrigin + harpoons.FireDirection * (ship.ShipRadius + 8f);
                    LockAt(aim);
                    Press(harpoons, aim);
                    return null;
                case EffectSource.EmpWarhead:
                    MountAimed<Missiles>(MissilesPath, ship, 1.2f, "EmpWarhead").Fire(hull, Projectiles);
                    return null;
                case EffectSource.ConcussionWave:
                    // Free on the plane, so a shove would show.
                    ship.Rigidbody.constraints = GamePlane.PositionConstraint;
                    BeginWave(hull);
                    return null;
                case EffectSource.SuppressingRippers:
                    var guns = MountAimed<Rippers>(RippersPath, ship, 0.75f, "Suppression");
                    return () => guns.HandleTrigger(new WeaponCommand { held = true, pressed = true, targetPoint = hull }, Projectiles);
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(source), source, null);
            }
        }

        [UnityTest]
        public IEnumerator Harpoon_TheShootersOwnGuardKeepsItsTrawl()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var trawl = MountHarpoons(ship);
            var enemy = SpawnExtra(1, trawl.FireOrigin + trawl.FireDirection * 24f, GamePlane.Rotation);
            Park(enemy, trawl.FireOrigin + trawl.FireDirection * (enemy.ShipRadius + 12f));
            LockAt(ship.Rigidbody.position);
            Press(trawl, enemy.Rigidbody.position);
            for (var i = 0; i < 40 && trawl.Tether == null; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(trawl.Tether, "the trawl hooked the enemy");
            Assert.AreSame(enemy, trawl.Tether.EndB.Ship);
            yield return Dash();
            Assert.IsTrue(guard.Guarding);
            for (var i = 0; i < 8; i++)
            {
                Assert.IsNotNull(trawl.Tether, "the shooter's own guard leaves its trawl up");
                Assert.Less(enemy.Status.ThrustScale, 1f);
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator Harpoon_GuardingWhileHooked_SnapsTheTrawlWithoutAThrow()
        {
            yield return SpawnVanguard();
            var shooter = SpawnExtra(1, Vector3.zero, GamePlane.Rotation);
            var weapon = MountHarpoons(shooter);
            LockAt(weapon.FireOrigin + weapon.FireDirection * (ship.ShipRadius + 8f));
            Press(weapon, ship.Rigidbody.position);
            for (var i = 0; i < 40 && weapon.Tether == null; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether, "the trawl hooked");
            yield return new WaitForFixedUpdate();
            Assert.Less(ship.Status.ThrustScale, 1f, "test premise: the cable is dragging");

            yield return Dash();
            for (var i = 0; i < 3 && weapon.Tether != null; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNull(weapon.Tether, "guarding snaps the cable");
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut), "the snap is not a throw");
            for (var i = 0; i < 4; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(1f, ship.Status.ThrustScale, 1e-4f, "the drag ends with the cable");
        }

        private static readonly int DamageFlash = Shader.PropertyToID("_DamageFlash");

        private IEnumerator SpawnVanguard()
        {
            var prefab = TestAssets.Load<Ship>(VanguardPrefabPath);
            Assert.IsNotNull(prefab, VanguardPrefabPath);
            // Nose toward the missile's launch point, so the dash closes on it rather than outrunning it.
            ship = Object.Instantiate(prefab, WorldAim * TargetAlong, GamePlane.PlanePose(GamePlane.Normal, -WorldAim));
            ship.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            Assert.That(ship.Keystone, Is.InstanceOf<GuardDash>(), "Vanguard carries the Guard Dash");
        }

        private IEnumerator Dash()
        {
            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(ship.Keystone.Activations, Is.EqualTo(1));
        }

        // Pins the ship at its spot so the missile's straight flight meets it.
        private void Hold()
        {
            ship.Movement.Drive(default);
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.position = WorldAim * TargetAlong;
        }

        private Laser SpawnIncomingLaser(Vector3 at, Vector3 inward)
        {
            var laser = Object.Instantiate(TestAssets.Load<Laser>(LaserPrefabPath), at,
                GamePlane.PlanePose(GamePlane.Normal, inward));
            spawned.Add(laser.gameObject);
            laser.Initialize(rival);
            laser.GetComponent<Rigidbody>().linearVelocity = inward * laser.LaserSpeed;
            return laser;
        }

        private Missile SpawnIncomingMissile(Vector3 at, Vector3 inward)
        {
            var missile = Object.Instantiate(TestAssets.Load<Missile>(MissilePrefabPath), at,
                GamePlane.PlanePose(GamePlane.Normal, inward));
            spawned.Add(missile.gameObject);
            missile.Initialize(rival);
            missile.GetComponent<Rigidbody>().linearVelocity = inward * 15f;
            return missile;
        }

        private Missile LaunchMissileAtShip()
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<Missile>(MissilePrefabPath);
            Assert.IsNotNull(prefab, MissilePrefabPath);
            var shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            spawned.Add(shooter.gameObject);
            shooter.transform.position = -WorldAim * 20f;
            // The missile starts slow; launching half a unit off the hull keeps its flight inside the window.
            var shipCenter = WorldAim * TargetAlong;
            Assert.That(Physics.Raycast(shipCenter - WorldAim * 10f, WorldAim, out var surface, 20f, 1 << LayerIds.Ship),
                Is.True, "found the hull surface");
            var start = surface.point - WorldAim * 0.5f;
            var missile = Object.Instantiate(prefab, start, GamePlane.PlanePose(GamePlane.Normal, WorldAim));
            spawned.Add(missile.gameObject);
            missile.Initialize(shooter);
            missile.Launch(WorldAim, shipCenter);
            return missile;
#else
            Assert.Ignore("Requires Unity Editor assets.");
            return null;
#endif
        }

        private void LockAt(Vector3 at)
        {
            var onPlane = GamePlane.WorldPointOnPlane(at);
            ship.Movement.Drive(default);
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            ship.Rigidbody.position = onPlane;
            ship.transform.position = onPlane;
            ship.Rigidbody.constraints |= RigidbodyConstraints.FreezePosition;
            Physics.SyncTransforms();
        }

        private static void Park(Ship target, Vector3 at)
        {
            var onPlane = GamePlane.WorldPointOnPlane(at);
            target.Movement.enabled = false;
            target.Rigidbody.linearVelocity = Vector3.zero;
            target.Rigidbody.angularVelocity = Vector3.zero;
            target.Rigidbody.position = onPlane;
            target.transform.position = onPlane;
            Physics.SyncTransforms();
        }

        private Ship SpawnExtra(int team, Vector3 at, Quaternion rotation)
        {
            var extra = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), GamePlane.WorldPointOnPlane(at), rotation);
            extra.Initialize(team, 0, Projectiles);
            extra.Movement.enabled = false;
            extra.Rigidbody.linearVelocity = Vector3.zero;
            extra.Rigidbody.interpolation = RigidbodyInterpolation.None;
            extras.Add(extra);
            return extra;
        }

        private Harpoons MountHarpoons(Ship owner)
        {
            var weapon = Object.Instantiate(TestAssets.Load<Harpoons>(HarpoonPath), owner.transform);
            weapon.transform.localPosition = Vector3.zero;
            weapon.transform.localRotation = Quaternion.identity;
            foreach (var collider in owner.Colliders)
                if (collider) collider.enabled = false;
            return weapon;
        }

        private void Press(Harpoons weapon, Vector3 targetPoint) =>
            weapon.HandleTrigger(new WeaponCommand { pressed = true, held = true, targetPoint = targetPoint }, Projectiles);

        private T MountAimed<T>(string path, Ship target, float gap, string key) where T : WeaponComponent
        {
            var root = new GameObject("Shooter") { layer = LayerIds.Ship };
            spawned.Add(root);
            root.transform.SetPositionAndRotation(target.Rigidbody.position, GamePlane.PlanePose(GamePlane.Normal, WorldAim));
            root.AddComponent<StubShooter>();
            var weapon = Object.Instantiate(TestAssets.Load<T>(path), root.transform);
            if (key != null)
                weapon.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(BehaviourPath + key + ".asset") });
            var desired = target.Rigidbody.position - weapon.FireDirection * (target.ShipRadius + gap);
            root.transform.position += desired - weapon.FireOrigin;
            Physics.SyncTransforms();
            return weapon;
        }

        private void BeginBlast(Vector3 at)
        {
            var prefab = TestAssets.Load<IonBlast>(IonBlastPath);
            var blast = SimplePool<IonBlast>.Get(prefab, GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            blast.Begin(new IonStallLedger(1, null, blast.StallSeconds, blast.RepeatWindow, blast.RepeatScale, blast.FizzleSeconds));
            blasts.Add(blast);
        }

        private void BeginField(Vector3 at)
        {
            var spec = TestAssets.Load<IonBlast>(IonBlastPath);
            var field = SimplePool<IonStaticField>.Get(TestAssets.Load<IonStaticField>(IonFieldPath),
                GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            field.Begin(new IonStallLedger(1, null, spec.StallSeconds, spec.RepeatWindow, spec.RepeatScale, spec.FizzleSeconds));
            fields.Add(field);
        }

        private void BeginWave(Vector3 at)
        {
            var wave = SimplePool<ConcussionWave>.Get(TestAssets.Load<ConcussionWave>(WavePath),
                GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            wave.Begin(global::Ships.Registry.ShipId.Invalid);
            waves.Add(wave);
        }
    }
}
