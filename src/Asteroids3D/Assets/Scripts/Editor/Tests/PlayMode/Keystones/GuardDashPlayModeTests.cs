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
        public IEnumerator MissileInsideTheWindow_AppliesNothing_AndIsReportedBlocked()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var blocked = new List<DamageInfo>();
            ship.Damage.OnBlocked += blocked.Add;
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;

            yield return Dash();
            Assert.That(guard.Guarding, Is.True);
            Hold();
            var missile = LaunchMissileAtShip();

            for (var i = 0; i < MaxSteps && blocked.Count == 0 && missile; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            Assert.That(guard.Guarding, Is.True, "the missile detonated inside the window");
            Assert.That(blocked, Is.Not.Empty, "the detonation reached the ship and was dropped");
            Assert.That(ship.Damage.Health.CurrentValue, Is.EqualTo(health), "no hull damage inside the window");
            Assert.That(ship.Damage.Shield.CurrentValue, Is.EqualTo(shield), "no shield damage inside the window");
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
                Assert.That(radius, Is.EqualTo(11f));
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
                Assert.That(laser.Tint.Value, Is.EqualTo(new Color(1f, 0.85f, 0.35f, 1f)));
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
            Assert.That(shove, Is.LessThanOrEqualTo(12.01f), "even light ships receive a bounded kick");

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
        public IEnumerator Dash_HoldsEveryHullSurfaceWhiteForTheWindow_ThenRestoresIt()
        {
            yield return SpawnVanguard();
            yield return null;
            var surfaces = ship.VisualRig.Silhouette;
            Assert.That(surfaces, Is.Not.Empty);
            var block = new MaterialPropertyBlock();
            var baseColors = new Color[surfaces.Count];
            for (var i = 0; i < surfaces.Count; i++)
            {
                surfaces[i].GetPropertyBlock(block);
                baseColors[i] = block.HasColor(BaseColor) ? block.GetColor(BaseColor) : surfaces[i].sharedMaterial.GetColor(BaseColor);
            }

            yield return Dash();
            yield return null;
            foreach (var surface in surfaces)
            {
                surface.GetPropertyBlock(block);
                Assert.That(block.GetFloat(DamageFlash), Is.EqualTo(1f), $"{surface.name}: full flash inside the window");
                Assert.That(block.GetColor(BaseColor), Is.EqualTo(Color.white), $"{surface.name}: the guard's flash is white");
            }

            var guard = (GuardDash)ship.Keystone;
            while (guard.Guarding)
                yield return new WaitForFixedUpdate();
            var release = ship.Keystone.GetComponent<KeystoneFlash>().Release;
            yield return new WaitForSeconds(release);
            yield return null;

            for (var i = 0; i < surfaces.Count; i++)
            {
                surfaces[i].GetPropertyBlock(block);
                Assert.That(block.GetFloat(DamageFlash), Is.EqualTo(0f), $"{surfaces[i].name}: no flash after the window");
                Assert.That(block.GetColor(BaseColor), Is.EqualTo(baseColors[i]), $"{surfaces[i].name}: back to its base colour");
            }
        }

        [UnityTest]
        public IEnumerator IonBlast_DodgedWhileGuarding_DoesNotStallAfterTheWindow()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            LockAt(WorldAim * TargetAlong);
            var blast = BeginBlast(ship.Rigidbody.position + GamePlane.Right * 2f);

            var met = false;
            while (guard.Guarding)
            {
                yield return new WaitForFixedUpdate();
                if (!guard.Guarding) break;
                Assert.IsFalse(ship.Status.Has(StatusEffect.Stalled), "the front does not stall a guarding ship");
                if (guard.PaidActivations == 1) met = true;
            }

            Assert.IsTrue(met, "the expanding front reached the ship inside the window");
            Assert.AreEqual(1, guard.PaidActivations);
            Assert.IsTrue(blast.gameObject.activeSelf, "the same blast is still expanding");
            Assert.Less(blast.Radius, blast.MaxRadius);
            var held = 0;
            while (blast.gameObject.activeSelf && held < 40)
            {
                Assert.IsFalse(ship.Status.Has(StatusEffect.Stalled), "a front already met does not stall once the guard drops");
                yield return new WaitForFixedUpdate();
                held++;
            }
            Assert.Greater(held, 0, "the blast kept expanding after the window");
        }

        [UnityTest]
        public IEnumerator IonStaticField_GuardingSkipsTheField_ThenTheFieldCatches()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            LockAt(WorldAim * TargetAlong);
            var field = BeginField(ship.Rigidbody.position);

            var clean = 0;
            while (guard.Guarding)
            {
                yield return new WaitForFixedUpdate();
                if (!guard.Guarding) break;
                Assert.IsFalse(ship.Status.Has(StatusEffect.Stalled));
                Assert.IsFalse(ship.Status.Has(StatusEffect.Exposed));
                clean++;
            }

            Assert.Greater(clean, 0, "the ship stood in the field while guarding");
            Assert.AreEqual(1, guard.PaidActivations);
            Assert.IsTrue(field.gameObject.activeSelf, "the field outlasts the guard");
            for (var i = 0; i < 5 && !ship.Status.Has(StatusEffect.Stalled); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(ship.Status.Has(StatusEffect.Stalled), "the field catches a ship once the guard drops");
            Assert.IsTrue(ship.Status.Has(StatusEffect.Exposed));
        }

        [UnityTest]
        public IEnumerator Harpoon_AGuardedHullDropsTheDart_AndTheShootersOwnGuardKeepsItsTrawl()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            var shooter = SpawnExtra(1, Vector3.zero, GamePlane.Rotation);
            var weapon = MountHarpoons(shooter);
            var aim = weapon.FireOrigin + weapon.FireDirection * (ship.ShipRadius + 8f);
            LockAt(aim);
            Press(weapon, aim);

            for (var i = 0; i < 40 && weapon.InFlight && guard.Guarding; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(guard.Guarding, "the dart arrived inside the window");
            Assert.IsFalse(weapon.InFlight, "the dart disposed");
            Assert.IsNull(weapon.Tether, "the dart never hooked");
            Assert.IsEmpty(ship.LiveTethers);
            Assert.AreEqual(1, guard.PaidActivations);
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut));

            Object.DestroyImmediate(ship.gameObject);
            ship = null;
            yield return SpawnVanguard();
            guard = (GuardDash)ship.Keystone;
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
            Assert.AreEqual(0, guard.PaidActivations, "keeping its own cable pays nothing");
        }

        [UnityTest]
        public IEnumerator Harpoon_GuardingWhileHooked_SnapsTheTrawlWithoutAThrow()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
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
            Assert.AreEqual(1, guard.PaidActivations);
            for (var i = 0; i < 4; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(1f, ship.Status.ThrustScale, 1e-4f, "the drag ends with the cable");
        }

        [UnityTest]
        public IEnumerator EmpWarhead_BlockedDuringTheWindow_DoesNotJam()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            LockAt(ship.Rigidbody.position);
            var launcher = MountAimed<Missiles>(MissilesPath, ship, 1.2f, "EmpWarhead");
            var missile = (Missile)launcher.Fire(ship.Rigidbody.position, Projectiles);
            Assert.IsNotNull(missile);

            for (var i = 0; i < 40 && missile.gameObject.activeSelf && guard.Guarding; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsFalse(missile.gameObject.activeSelf, "the missile hit");
            Assert.IsTrue(guard.Guarding, "the hit landed inside the window");
            Assert.IsFalse(ship.Status.Has(StatusEffect.WeaponsJammed));
            Assert.AreEqual(1, guard.PaidActivations);
        }

        [UnityTest]
        public IEnumerator ConcussionWave_BlockedDuringTheWindow_DealsNoDamage_AndDoesNotShove()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            ship.Movement.enabled = false;
            ship.Rigidbody.constraints = GamePlane.PositionConstraint;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;
            var wave = BeginWave(ship.Rigidbody.position);

            var blocked = false;
            for (var i = 0; i < 40 && guard.Guarding; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(ship.Rigidbody.linearVelocity.magnitude, Is.LessThan(0.25f), "no knockback");
                if (guard.PaidActivations == 1) blocked = true;
                if (blocked && wave && wave.Radius > ship.ShipRadius + 0.5f) break;
            }

            Assert.IsTrue(guard.Guarding, "the wave met the ship inside the window");
            Assert.IsTrue(blocked);
            Assert.AreEqual(health, ship.Damage.Health.CurrentValue);
            Assert.AreEqual(shield, ship.Damage.Shield.CurrentValue);
        }

        [UnityTest]
        public IEnumerator SuppressingRippers_BlockedDuringTheWindow_DoNotSuppress()
        {
            yield return SpawnVanguard();
            yield return Dash();
            var guard = (GuardDash)ship.Keystone;
            LockAt(ship.Rigidbody.position);
            var blocked = 0;
            ship.Damage.OnBlocked += _ => blocked++;
            var guns = MountAimed<Rippers>(RippersPath, ship, 0.75f, "Suppression");

            while (guard.Guarding)
            {
                guns.HandleTrigger(new WeaponCommand { held = true, pressed = true, targetPoint = ship.Rigidbody.position }, Projectiles);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(blocked, Is.GreaterThanOrEqualTo(5), "enough blocked slugs to have been steady fire");
            Assert.IsFalse(ship.Status.Has(StatusEffect.Suppressed));
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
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

        private IonBlast BeginBlast(Vector3 at)
        {
            var prefab = TestAssets.Load<IonBlast>(IonBlastPath);
            var blast = SimplePool<IonBlast>.Get(prefab, GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            blast.Begin(new IonStallLedger(1, null, blast.StallSeconds, blast.RepeatWindow, blast.RepeatScale, blast.FizzleSeconds));
            blasts.Add(blast);
            return blast;
        }

        private IonStaticField BeginField(Vector3 at)
        {
            var spec = TestAssets.Load<IonBlast>(IonBlastPath);
            var field = SimplePool<IonStaticField>.Get(TestAssets.Load<IonStaticField>(IonFieldPath),
                GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            field.Begin(new IonStallLedger(1, null, spec.StallSeconds, spec.RepeatWindow, spec.RepeatScale, spec.FizzleSeconds));
            fields.Add(field);
            return field;
        }

        private ConcussionWave BeginWave(Vector3 at)
        {
            var wave = SimplePool<ConcussionWave>.Get(TestAssets.Load<ConcussionWave>(WavePath),
                GamePlane.WorldPointOnPlane(at), Quaternion.identity);
            wave.Begin(global::Ships.Registry.ShipId.Invalid);
            waves.Add(wave);
            return wave;
        }
    }
}
