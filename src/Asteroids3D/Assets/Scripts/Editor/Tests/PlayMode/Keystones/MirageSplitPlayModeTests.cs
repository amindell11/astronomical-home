#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat;
using Combat.Projectiles;
using Combat.Weapons;
using Damage;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Ships.Mods;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEditor;
using Utils;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class MirageSplitPlayModeTests : AIIntegrationFixture
    {
        private const string NightshadePath = "Assets/Prefabs/Ships/Nightshade.prefab";
        private const string MissilePath = "Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab";
        private const string MiragePath = "Assets/Settings/Ships/Keystones/Mods/MirageSplit.asset";

        private readonly List<GameObject> spawned = new();
        private readonly List<Ship> extras = new();
        private Ship nightshade;
        private Stealth stealth;

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public global::Ships.Registry.ShipId Id => global::Ships.Registry.ShipId.Invalid;
        }

        public override void TearDown()
        {
            if (Projectiles != null) Projectiles.ReturnAllToPool();
            foreach (var decoy in Object.FindObjectsByType<CloakDecoy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (decoy) Object.DestroyImmediate(decoy.gameObject);
            SimplePool<CloakDecoy>.Clear();
            foreach (var ship in extras)
                ShipTestFactory.DestroyShip(ship);
            extras.Clear();
            ShipTestFactory.DestroyShip(nightshade);
            nightshade = null;
            stealth = null;
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator MirageSplit_SpawnsCruisingDecoy_BreaksLocks_AndNeverRegistersAsShip()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            HoldMirage();
            var missile = LaunchTrackingMissile(GamePlane.WorldPointToPlane(nightshade.transform.position) - new Vector2(0f, 30f));
            yield return new WaitForFixedUpdate();
            Assert.That(nightshade.Lock.Trackers, Has.Count.EqualTo(1));

            var ships = Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Length;
            var listed = registry.ActiveShips.Count;
            var initialRotation = nightshade.transform.rotation;
            stealth.TriggerMirage(nightshade.Kinematics);

            Assert.That(stealth.Active, Is.True);
            Assert.That(nightshade.Lock.IsConcealed, Is.True);
            Assert.That(nightshade.Lock.Trackers, Is.Empty, "the track breaks on the step the split starts");
            Assert.That(missile.gameObject.activeSelf, Is.True, "the missile flies on, lost");
            var decoy = stealth.ActiveDecoy;
            Assert.That(decoy, Is.Not.Null);
            Assert.That(decoy.GetComponent<Ship>(), Is.Null, "the hologram is not a ship");
            Assert.That(Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Length, Is.EqualTo(ships));
            Assert.That(registry.ActiveShips.Count, Is.EqualTo(listed));
            Assert.That(Tracked(decoy), Is.True, "the hologram is registered as a projectile");

            var angle = Tunable("mirageSplitAngleDegrees");
            var minSpeed = Tunable("mirageDecoyMinSpeed");
            var kickSeconds = Tunable("mirageSplitKickSeconds");
            Assert.That(Quaternion.Angle(decoy.transform.rotation, initialRotation), Is.LessThan(0.2f),
                "the hologram starts with the ship's heading");
            var settleSteps = Mathf.CeilToInt(kickSeconds / Time.fixedDeltaTime) + 1;
            for (var i = 0; i < settleSteps; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(decoy.gameObject.activeSelf, Is.True);
            var forkAngle = Vector3.SignedAngle(initialRotation * Vector3.up, decoy.transform.up, GamePlane.Normal);
            Assert.That(Mathf.Abs(forkAngle), Is.EqualTo(angle).Within(2f));
            var lateral = GamePlane.WorldDirToPlane(initialRotation * Vector3.right);
            Assert.That(Vector2.Dot(nightshade.Kinematics.vel, lateral) * Mathf.Sign(forkAngle), Is.GreaterThan(0f),
                "the real ship takes the opposite branch");

            var start = decoy.transform.position;
            const int cruiseSteps = 5;
            for (var i = 0; i < cruiseSteps; i++)
                yield return new WaitForFixedUpdate();
            var moved = decoy.transform.position - start;
            Assert.That(Vector3.Dot(moved.normalized, decoy.transform.up), Is.GreaterThan(0.98f));
            Assert.That(moved.magnitude, Is.EqualTo(minSpeed * cruiseSteps * Time.fixedDeltaTime)
                .Within(minSpeed * Time.fixedDeltaTime + 0.05f));
        }

        [UnityTest]
        public IEnumerator MirageSplit_ShootingDecoy_ShattersDetonatesIonBlastAndRevealsOwner()
        {
            yield return SpawnConcealed();
            yield return WaitForVisibleSplit();
            var decoy = stealth.ActiveDecoy;
            var ally = SpawnExtra(new Vector3(40f, 0f, 0f), team: 1);
            Assert.That(decoy.TakeDamage(Hit(ally, 40f)), Is.EqualTo(0f));
            Assert.That(decoy.gameObject.activeSelf, Is.True, "the owner's team cannot pop its own hologram");
            Assert.That(LiveBlasts(), Is.EqualTo(0));
            Assert.That(stealth.Active, Is.True);

            var foe = SpawnExtra(new Vector3(-40f, 0f, 0f), team: 0);
            Assert.That(decoy.TakeDamage(Hit(foe, 40f)), Is.EqualTo(0f));
            Assert.That(decoy.gameObject.activeSelf, Is.False);
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(stealth.Active, Is.False, "popping the hologram reveals the owner");
            Assert.That(nightshade.Lock.IsConcealed, Is.False);
            Assert.That(LiveBlasts(), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MirageSplit_ArmedGrenadeHitsDecoyAndTriggersIonBlast()
        {
            yield return SpawnConcealed();
            yield return WaitForVisibleSplit();
            var decoy = stealth.ActiveDecoy;
            var direction = -decoy.transform.up;
            var prefab = TestAssets.Load<Grenade>("Assets/Prefabs/Weapons/Projectiles/GrenadeCharge.prefab");
            var grenade = Object.Instantiate(prefab, decoy.transform.position - direction * 4f,
                GamePlane.PlanePose(GamePlane.Normal, direction));
            spawned.Add(grenade.gameObject);
            grenade.Initialize(SpawnExtra(new Vector3(40f, 0f, 0f), team: 0));
            grenade.armingTime = 0f;
            grenade.Spawned += Projectiles.Register;
            IDamageable struck = null;
            grenade.Hit += (_, target) => struck = target;
            grenade.Launch(direction, decoy.transform.position + direction * 10f);
            for (var i = 0; i < 10 && grenade.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(struck, Is.SameAs(decoy));
            yield return new WaitForFixedUpdate();
            Assert.That(LiveBlasts(), Is.EqualTo(1));
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(stealth.Active, Is.False);
        }

        [UnityTest]
        public IEnumerator MirageSplit_HarpoonShattersDecoyWithoutAttaching()
        {
            yield return SpawnConcealed();
            yield return WaitForVisibleSplit();
            var decoy = stealth.ActiveDecoy;
            var direction = -decoy.transform.up;
            var prefab = TestAssets.Load<Harpoon>("Assets/Prefabs/Weapons/Projectiles/HarpoonProjectile.prefab");
            var hook = Object.Instantiate(prefab, decoy.transform.position - direction * 4f,
                GamePlane.PlanePose(GamePlane.Normal, direction));
            spawned.Add(hook.gameObject);
            var latched = false;
            hook.Hooked += (_, _) => latched = true;
            hook.Initialize(SpawnExtra(new Vector3(40f, 0f, 0f), team: 0));
            hook.Launch(direction, decoy.transform.position);
            for (var i = 0; i < 10 && hook.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(latched, Is.False);
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(LiveBlasts(), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MirageSplit_ShootingRealOwner_DismissesDecoyWithoutIonBlast()
        {
            yield return SpawnConcealed();
            yield return WaitForVisibleSplit();
            var decoy = stealth.ActiveDecoy;
            DealDamage(nightshade, 40f);

            Assert.That(stealth.Active, Is.False);
            Assert.That(nightshade.Lock.IsConcealed, Is.False);
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(decoy.gameObject.activeSelf, Is.False);
            Assert.That(LiveBlasts(), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MirageSplit_PassesIncomingFireAndBlocksHitEffectsWhileVanished()
        {
            yield return SpawnConcealed();
            var decoy = stealth.ActiveDecoy;
            var foe = SpawnExtra(new Vector3(40f, 0f, 0f), team: 0);
            var hull = nightshade.Damage.Health.CurrentValue;
            var shield = nightshade.Damage.Shield.CurrentValue;
            var hit = Hit(foe, 40f);
            nightshade.Damage.TakeDamage(hit);
            decoy.TakeDamage(hit);
            Assert.That(nightshade.Damage.TryBlockEffect(), Is.True);

            var origin = nightshade.transform.position;
            var direction = nightshade.transform.up;
            var prefab = TestAssets.Load<Laser>("Assets/Prefabs/Weapons/Projectiles/Laser.prefab");
            var bolt = Object.Instantiate(prefab, origin - direction * 4f,
                GamePlane.PlanePose(GamePlane.Normal, direction));
            spawned.Add(bolt.gameObject);
            bolt.Initialize(foe);
            bolt.Launch(direction, origin + direction * 10f);
            var crossingSteps = Mathf.CeilToInt(0.3f / Time.fixedDeltaTime);
            for (var i = 0; i < crossingSteps && bolt.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(bolt.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Dot(bolt.transform.position - origin, direction), Is.GreaterThan(2f),
                "the bolt travels through the fork's starting point");
            Assert.That(stealth.Vanishing, Is.True);
            Assert.That(nightshade.Damage.Health.CurrentValue, Is.EqualTo(hull));
            Assert.That(nightshade.Damage.Shield.CurrentValue, Is.EqualTo(shield));
            Assert.That(stealth.ActiveDecoy, Is.SameAs(decoy));
            Assert.That(LiveBlasts(), Is.Zero);

            yield return WaitForVisibleSplit();
            Assert.That(nightshade.Damage.TryBlockEffect(), Is.False);
        }

        [UnityTest]
        public IEnumerator MirageSplit_VanishesThenHoldsFireForHalfASecondAfterTheForkAppears()
        {
            yield return SpawnConcealed();
            var startedAt = Time.fixedTime;
            var decoy = stealth.ActiveDecoy;
            var primary = TestAssets.Load<WeaponComponent>("Assets/Prefabs/Weapons/Rippers.prefab");
            nightshade.Reequip(primary, nightshade.Weapons.SecondaryMountPrefab);
            var weapons = nightshade.Weapons.Arm(Projectiles);
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            var command = new WeaponCommand { held = true, pressed = true, targetPoint = aim };
            var fired = 0;
            nightshade.Weapons.Fired += _ => fired++;

            yield return null;
            Assert.That(nightshade.VisualRig.gameObject.activeSelf, Is.True);
            foreach (var surface in nightshade.VisualRig.Silhouette)
                Assert.That(surface.forceRenderingOff, Is.True);
            Assert.That(decoy.GetComponentsInChildren<Renderer>(), Is.Empty);
            while (stealth.Vanishing && Time.fixedTime - startedAt < 0.6f)
            {
                Assert.That(nightshade.Weapons.Context.CanFire, Is.False);
                weapons.Fire(WeaponSlot.Primary, command);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(stealth.Vanishing, Is.False);
            Assert.That(Time.fixedTime - startedAt, Is.EqualTo(0.5f).Within(Time.fixedDeltaTime + 0.002f));

            yield return null;
            foreach (var surface in nightshade.VisualRig.Silhouette)
                Assert.That(surface.forceRenderingOff, Is.False);
            Assert.That(decoy.GetComponentsInChildren<Renderer>(), Is.Not.Empty);
            Assert.That(Vector3.Distance(decoy.transform.position, nightshade.transform.position), Is.GreaterThan(1f));
            while (Time.fixedTime - startedAt < 0.95f)
            {
                Assert.That(nightshade.Weapons.Context.CanFire, Is.False);
                weapons.Fire(WeaponSlot.Primary, command);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(fired, Is.Zero);
            Assert.That(stealth.ActiveDecoy, Is.SameAs(decoy));

            while (Time.fixedTime - startedAt < 1.1f && fired == 0)
            {
                weapons.Fire(WeaponSlot.Primary, command);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(nightshade.Weapons.Context.CanFire, Is.True);
            Assert.That(fired, Is.EqualTo(1));
            Assert.That(stealth.Active, Is.False, "the first shot ends stealth");
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(LiveBlasts(), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MirageSplit_WindowExpiry_DismissesDecoyWithoutIonBlast()
        {
            yield return SpawnConcealed();
            yield return WaitForVisibleSplit();
            var steps = Mathf.CeilToInt(stealth.Window / Time.fixedDeltaTime) + 3;
            for (var i = 0; i < steps - 6; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.ActiveDecoy, Is.Not.Null, "the visible split keeps its full window");
            for (var i = 0; i < 6; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.False, "an unfired window ends on its own");
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(LiveBlasts(), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MirageSplit_TriggerMirage_RefreshesCooldownAndSplitsImmediately()
        {
            yield return SpawnConcealed();
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Ready, Is.False);
            Assert.That(stealth.Activations, Is.EqualTo(1));
            var cruised = stealth.ActiveDecoy.transform.position;

            stealth.TriggerMirage(nightshade.Kinematics);

            Assert.That(stealth.Activations, Is.EqualTo(2));
            Assert.That(stealth.Ready, Is.False, "the split spends a fresh cooldown");
            Assert.That(stealth.CooldownRemaining, Is.EqualTo(stealth.Cooldown).Within(1e-3f));
            Assert.That(stealth.Active, Is.True);
            Assert.That(nightshade.Lock.IsConcealed, Is.True);
            var decoy = stealth.ActiveDecoy;
            Assert.That(decoy, Is.Not.Null);
            Assert.That(decoy.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(decoy.transform.position, cruised), Is.GreaterThan(0.2f),
                "the previous hologram was dismissed");
            Assert.That(Vector3.Distance(decoy.transform.position, nightshade.transform.position), Is.LessThan(0.05f),
                "a new hologram splits immediately");
            Assert.That(LiveBlasts(), Is.EqualTo(0));
        }

        private IEnumerator SpawnConcealed()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            HoldMirage();
            stealth.TriggerMirage(nightshade.Kinematics);
            Assert.That(stealth.Active, Is.True, "Mirage split conceals on escalation");
            Assert.That(stealth.ActiveDecoy, Is.Not.Null, "and leaves a hologram");
        }

        private IEnumerator WaitForVisibleSplit()
        {
            var steps = Mathf.CeilToInt(0.6f / Time.fixedDeltaTime);
            for (var i = 0; i < steps && stealth.Vanishing; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Vanishing, Is.False);
        }

        private void HoldMirage()
        {
            var mod = TestAssets.Load<KeystoneMod>(MiragePath);
            Assert.That(mod, Is.Not.Null, MiragePath);
            stealth.Behaviours.Set(new BehaviourMod[] { mod });
            Assert.That(stealth.HasMirage, Is.True, "Mirage split is wired on the kit and held");
            using var data = new SerializedObject(stealth);
            Assert.That(data.FindProperty("decoyPrefab").objectReferenceValue, Is.Not.Null, "Nightshade_Stealth.decoyPrefab");
            Assert.That(data.FindProperty("decoyIonBlastPrefab").objectReferenceValue, Is.Not.Null,
                "Nightshade_Stealth.decoyIonBlastPrefab");
        }

        private IEnumerator SpawnNightshade(Vector3 at, int team)
        {
            nightshade = Object.Instantiate(TestAssets.Load<Ship>(NightshadePath), at, GamePlane.Rotation);
            nightshade.Initialize(team, 0, Projectiles);
            registry.ActiveShips.Add(nightshade);
            yield return new WaitForFixedUpdate();
            stealth = nightshade.Keystone as Stealth;
            Assert.That(stealth, Is.Not.Null, "Nightshade carries Stealth");
        }

        private Ship SpawnExtra(Vector3 at, int team)
        {
            var ship = ShipTestFactory.CreateDefaultShipAt(at, GamePlane.Rotation, Projectiles, team);
            Assert.That(ship, Is.Not.Null);
            extras.Add(ship);
            return ship;
        }

        private Missile LaunchTrackingMissile(Vector2 from)
        {
            var shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            spawned.Add(shooter.gameObject);
            var heading = GamePlane.PlaneDirToWorld(Vector2.up);
            var missile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Missile>(MissilePath),
                GamePlane.PlanePointToWorld(from), GamePlane.PlanePose(GamePlane.Normal, heading));
            spawned.Add(missile.gameObject);
            missile.Initialize(shooter);
            missile.Launch(heading, nightshade.transform.position);
            missile.SetTarget(nightshade, holdFor: 0f);
            return missile;
        }

        private float Tunable(string propertyName)
        {
            using var data = new SerializedObject(stealth);
            var property = data.FindProperty(propertyName);
            Assert.That(property, Is.Not.Null, propertyName);
            return property.floatValue;
        }

        private int LiveBlasts()
        {
            var count = 0;
            Projectiles.ForEachLive(item =>
            {
                var blast = item as IonBlast;
                if (blast) count++;
            });
            return count;
        }

        private bool Tracked(CloakDecoy decoy)
        {
            var tracked = false;
            Projectiles.ForEachLive(item =>
            {
                if (item == decoy) tracked = true;
            });
            return tracked;
        }

        private static DamageInfo Hit(Ship attacker, float amount) =>
            new(amount, DamageKind.Laser, attacker.Id, 0f, Vector3.zero, attacker.transform.position, false, attacker);

    }
}
#endif
