using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using NUnit.Framework;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
#if UNITY_EDITOR
using UnityEditor;
using Substrate;
#endif

namespace Tests.PlayMode
{
    /// <summary>
    /// The concussion charge flies straight at its target point (clamped to max range) and brakes to
    /// rest there. Being shot detonates it at once — the owner's fire included. Once armed it also
    /// detonates on arrival, on contact or with a ship inside its proximity radius — never the
    /// owner's hull. Its wave sweeps outward hitting everything once, the shooter included,
    /// with damage and push falling off toward the rim; the push lands where the wave meets each hull.
    /// </summary>
    [Category("Weapons")]
    public class ConcussionGrenadePlayModeTests : PlayModeWorldFixture
    {
        private const string GrenadesPrefabPath = "Assets/Prefabs/Weapons/Grenades.prefab";
        private const string LasersPrefabPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string ImplosionPath = "Assets/Settings/Weapons/Mods/Behaviours/Implosion.asset";

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();

            base.TearDown();
        }

        private sealed class MovingShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity { get; set; }
            public Rigidbody Body => GetComponent<Rigidbody>();
            public Ships.Registry.ShipId Id => Ships.Registry.ShipId.Invalid;
        }

        private sealed class DamageRecorder : MonoBehaviour, IDamageable
        {
            public float TotalDamage { get; private set; }

            public float TakeDamage(in DamageInfo hit)
            {
                TotalDamage += hit.Amount;
                return 0f;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        private static DamageInfo Shot(Vector3 point) =>
            new(1f, DamageKind.Laser, Ships.Registry.ShipId.Invalid, 0.1f, Vector3.zero, point);

        private static Vector3 Plane(float x, float y) => GamePlane.PlaneDirToWorld(new Vector2(x, y));

        /// <summary>A shooter root at <paramref name="position"/> with the weapon mounted as a child, nose along the plane's forward axis.</summary>
        private T MountWeapon<T>(string prefabPath, Vector3 position, out MovingShooter shooter) where T : WeaponComponent
        {
            var ship = new GameObject("Shooter") { layer = LayerIds.Ship };
            spawned.Add(ship);
            ship.transform.SetPositionAndRotation(position, GamePlane.Rotation);
            shooter = ship.AddComponent<MovingShooter>();
            return Mount<T>(prefabPath, ship);
        }

        private T Mount<T>(string prefabPath, GameObject ship) where T : WeaponComponent
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<T>(prefabPath);
            Assert.IsNotNull(prefab, $"Failed to load weapon prefab at {prefabPath}");
            var weapon = Object.Instantiate(prefab, ship.transform);
            spawned.Add(weapon.gameObject);
            return weapon;
#else
            Assert.Ignore("Requires Unity Editor assets.");
            return null;
#endif
        }

        private Grenades MountWeapon(out MovingShooter shooter) =>
            MountWeapon<Grenades>(GrenadesPrefabPath, Vector3.zero, out shooter);

        private Grenades MountWeapon(Vector3 position) =>
            MountWeapon<Grenades>(GrenadesPrefabPath, position, out _);

        private DamageRecorder CreateTarget(Vector3 position, string name = "WaveTarget")
        {
            var go = new GameObject(name) { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<SphereCollider>().radius = 0.5f;
            var recorder = go.AddComponent<DamageRecorder>();
            DamageableColliderRegistration.Register(recorder);
            return recorder;
        }

        private DamageRecorder CreateRock(Vector3 position)
        {
            var rock = CreateTarget(position, "Rock");
            rock.gameObject.layer = LayerIds.Asteroid;
            return rock;
        }

        private static Rigidbody AddBody(Component target)
        {
            var body = target.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            return body;
        }

        private static ConcussionWave FindActiveWave()
        {
            var waves = Object.FindObjectsByType<ConcussionWave>(FindObjectsSortMode.None);
            return waves.Length > 0 ? waves[0] : null;
        }

        private static IEnumerator StepUntilGone(Component charge, int maxSteps)
        {
            for (var i = 0; i < maxSteps && charge.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
        }

        private sealed class Flight
        {
            public int Steps;
            public Vector3? DetonatedAt;
            public float Seconds => Steps * Time.fixedDeltaTime;
        }

        private static IEnumerator FlyUntilGone(Grenade grenade, Flight flight, int maxSteps, System.Action beforeEachStep = null)
        {
            grenade.OnDetonated += at => flight.DetonatedAt = at;
            while (flight.Steps < maxSteps && grenade.gameObject.activeSelf)
            {
                beforeEachStep?.Invoke();
                yield return new WaitForFixedUpdate();
                flight.Steps++;
            }
        }

        private static int StepsToArm(Grenade grenade) => Mathf.CeilToInt(grenade.armingTime / Time.fixedDeltaTime);

        /// <summary>Keeps <paramref name="ship"/> abeam of the flying charge, half its proximity radius off, never touching it.</summary>
        private static System.Action Alongside(Component ship, Grenade grenade) => () =>
        {
            ship.transform.position = grenade.transform.position + Plane(1f, 0f) * (grenade.proximityRadius * 0.5f);
            Physics.SyncTransforms();
        };

        private static IEnumerator SweepFullWave()
        {
            var wave = FindActiveWave();
            Assert.IsNotNull(wave);
            for (var i = 0; i < 500 && wave.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(wave.gameObject.activeSelf, "The wave ran its full sweep.");
        }

        [Test]
        public void Detonation_RaisesOneImpactOnTheShootersChannel()
        {
            var shooter = ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero);
            spawned.Add(shooter.gameObject);
            var weapon = Mount<Grenades>(GrenadesPrefabPath, shooter.gameObject);
            var impacts = new List<Vector3>();
            shooter.Shake.Impacted += impacts.Add;
            var grenade = (Grenade)weapon.Fire(weapon.firePoint.position + Plane(0f, 20f), Projectiles);
            var point = grenade.transform.position;

            Assert.That(impacts, Is.Empty);
            grenade.TakeDamage(Shot(point));
            Assert.That(impacts, Is.EqualTo(new[] { point }));
        }

        [Test]
        public void EquippingTheWeapon_WarmsPoolsWithoutAPhantomBurst()
        {
            MountWeapon(out _);

            Assert.IsNull(FindActiveWave(), "Pool warmup must not leave an active wave.");
            Assert.AreEqual(0, Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None).Length,
                "Pool warmup must not fire the detonation burst (it activates the pooled wave once).");
        }

        [Test]
        public void Launch_HeadsStraightAtTheTargetPoint_WithoutTheShooterVelocity()
        {
            var weapon = MountWeapon(out var shooter);
            shooter.Velocity = Plane(0f, 10f);

            var grenade = weapon.Fire(weapon.firePoint.position + Plane(15f, 0f), Projectiles) as Grenade;

            Assert.IsNotNull(grenade, "Firing releases a charge.");
            var velocity = grenade.GetComponent<Rigidbody>().linearVelocity;
            Assert.Greater(Vector3.Dot(velocity, Plane(1f, 0f)), 1f, "The charge launches toward the target point, any direction.");
            Assert.AreEqual(0f, Vector3.Dot(velocity, Plane(0f, 1f)), 0.001f, "The shooter's velocity is not inherited.");
        }

        [UnityTest]
        public IEnumerator Launch_IsAnnouncedOnTheWeaponReadouts_UntilTheChargeEnds()
        {
            var weapon = MountWeapon(out _);
            var launches = weapon.Readouts.OfType<IChargeLaunchReadout>().SingleOrDefault();
            Assert.IsNotNull(launches, "The launcher surfaces its launches as a HUD readout.");
            IChargeFlight announced = null;
            launches.Launched += flight => announced = flight;

            var grenade = weapon.Fire(weapon.firePoint.position + Plane(8f, 0f), Projectiles) as Grenade;

            Assert.AreSame(grenade, announced, "Each launched charge is announced.");
            Assert.AreEqual(grenade.TargetPoint, announced.TargetPoint, "The announcement carries the clamped target point.");
            var ends = 0;
            announced.Ended += () => ends++;

            yield return StepUntilGone(grenade, 200);

            Assert.AreEqual(1, ends, "The flight ends once, when the charge leaves play.");
        }

        [UnityTest]
        public IEnumerator Charge_ComesToRestOnTheTargetPoint_AndDetonatesThere()
        {
            var weapon = MountWeapon(out _);
            var point = weapon.firePoint.position + Plane(-12f, 9f);
            var grenade = weapon.Fire(point, Projectiles) as Grenade;
            Vector3? detonatedAt = null;
            grenade.OnDetonated += at => detonatedAt = at;

            yield return StepUntilGone(grenade, 200);

            Assert.IsTrue(detonatedAt.HasValue, "The charge detonates on arrival.");
            Assert.Less(Vector3.Distance(detonatedAt.Value, point), 0.1f, "The charge brakes to rest on its target point.");
            Assert.IsNotNull(FindActiveWave(), "Arrival spawns the wave.");
        }

        [UnityTest]
        public IEnumerator Charge_CoastsAtLaunchSpeed_ThenBurnsToRest()
        {
            var weapon = MountWeapon(out _);
            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 1f) * 100f, Projectiles) as Grenade;
            var body = grenade.GetComponent<Rigidbody>();
            var coastSteps = Mathf.FloorToInt((grenade.MaxDistance - grenade.BurnDistance) / grenade.LaunchSpeed / Time.fixedDeltaTime) - 1;

            for (var i = 0; i < coastSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(grenade.Burning, $"Still coasting at step {i}.");
                Assert.AreEqual(grenade.LaunchSpeed, body.linearVelocity.magnitude, 0.01f, "A coasting charge keeps its launch speed.");
            }

            for (var i = 0; i < 4 && !grenade.Burning; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(grenade.Burning, "The burn lights at the burn distance.");
            yield return new WaitForFixedUpdate();
            Assert.Less(body.linearVelocity.magnitude, grenade.LaunchSpeed, "The burn slows the charge.");
        }

        [Test]
        public void TargetPointPastMaxRange_IsClampedAlongTheLine_AndStillFires()
        {
            var weapon = MountWeapon(out _);
            var origin = weapon.firePoint.position;

            var grenade = weapon.Fire(origin + Plane(3f, 4f) * 100f, Projectiles) as Grenade;

            Assert.IsNotNull(grenade, "A shot past max range still fires.");
            var expected = origin + Plane(0.6f, 0.8f) * grenade.MaxDistance;
            Assert.Less(Vector3.Distance(grenade.TargetPoint, expected), 0.01f, "The point moves to max range along the same line.");
        }

        [UnityTest]
        public IEnumerator PointBlankCharge_HoldsInPlace_AndDetonatesTheMomentItArms()
        {
            var weapon = MountWeapon(out _);
            var grenade = weapon.Fire(weapon.firePoint.position, Projectiles) as Grenade;
            var launchedAt = grenade.transform.position;
            var flight = new Flight();

            yield return FlyUntilGone(grenade, flight, 200);

            Assert.IsTrue(flight.DetonatedAt.HasValue, "The charge detonates once armed.");
            Assert.GreaterOrEqual(flight.Seconds, grenade.armingTime - 0.001f, "Arriving at once, it still waits out the arming time.");
            Assert.LessOrEqual(flight.Steps, StepsToArm(grenade) + 1, "It detonates the moment it arms.");
            Assert.Less(Vector3.Distance(flight.DetonatedAt.Value, launchedAt), 0.1f, "It held on its point until then.");
        }

        [UnityTest]
        public IEnumerator ContactBeforeArming_DoesNotDetonate()
        {
            var weapon = MountWeapon(out _);
            var origin = weapon.firePoint.position;
            var point = origin + Plane(0f, 20f);
            CreateRock(origin + Plane(0f, 3f));

            var grenade = weapon.Fire(point, Projectiles) as Grenade;
            var flight = new Flight();
            yield return FlyUntilGone(grenade, flight, 200);

            Assert.IsTrue(flight.DetonatedAt.HasValue);
            Assert.GreaterOrEqual(flight.Seconds, grenade.armingTime - 0.001f, "Contact before arming did not set it off.");
            Assert.Less(Vector3.Distance(flight.DetonatedAt.Value, point), 0.1f, "It flew through the rock and on to its point.");
        }

        [UnityTest]
        public IEnumerator ContactAfterArming_Detonates()
        {
            var weapon = MountWeapon(out _);
            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 100f), Projectiles) as Grenade;
            for (var i = 0; i <= StepsToArm(grenade); i++)
                yield return new WaitForFixedUpdate();

            var target = grenade.TargetPoint;
            var ahead = target - grenade.transform.position;
            Assume.That(ahead.magnitude, Is.GreaterThan(2f), "The armed charge is still in flight.");
            var rock = CreateRock(grenade.transform.position + ahead * 0.5f);
            var flight = new Flight();
            yield return FlyUntilGone(grenade, flight, 60);

            Assert.IsTrue(flight.DetonatedAt.HasValue, "Contact detonated the armed charge.");
            Assert.Less(Vector3.Distance(flight.DetonatedAt.Value, rock.transform.position),
                Vector3.Distance(flight.DetonatedAt.Value, target), "It blew on the rock, short of its target point.");
        }

        [UnityTest]
        public IEnumerator EnemyShipInProximityRadius_DetonatesTheChargeOnArming_WithoutContact()
        {
            var weapon = MountWeapon(out _);
            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 100f), Projectiles) as Grenade;
            var enemy = CreateTarget(grenade.transform.position, "Enemy");
            var flight = new Flight();

            yield return FlyUntilGone(grenade, flight, 200, Alongside(enemy, grenade));

            Assert.IsTrue(flight.DetonatedAt.HasValue, "The enemy alongside set the charge off.");
            Assert.GreaterOrEqual(flight.Seconds, grenade.armingTime - 0.001f, "Not before it armed, though the enemy was in range from launch.");
            Assert.LessOrEqual(flight.Steps, StepsToArm(grenade) + 1, "An enemy already inside the radius detonates it the moment it arms.");
            Assert.Greater(Vector3.Distance(flight.DetonatedAt.Value, grenade.TargetPoint), 1f, "It blew in flight, not on arrival.");
        }

        [UnityTest]
        public IEnumerator OwnerShipInProximityRadius_NeverDetonatesTheCharge()
        {
            var weapon = MountWeapon(out var shooter);
            shooter.gameObject.AddComponent<SphereCollider>().radius = 0.5f;
            DamageableColliderRegistration.Register(shooter.gameObject.AddComponent<DamageRecorder>());
            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 100f), Projectiles) as Grenade;
            var flight = new Flight();

            yield return FlyUntilGone(grenade, flight, 200, Alongside(shooter, grenade));

            Assert.IsTrue(flight.DetonatedAt.HasValue);
            Assert.Less(Vector3.Distance(flight.DetonatedAt.Value, grenade.TargetPoint), 0.1f,
                "Only arrival set it off — its owner's hull alongside never did.");
        }

        [UnityTest]
        public IEnumerator OwnerHull_DoesNotDetonateTheCharge()
        {
            var weapon = MountWeapon(out var shooter);
            AddBody(shooter).isKinematic = true;
            shooter.gameObject.AddComponent<SphereCollider>().radius = 3f;
            DamageableColliderRegistration.Register(shooter.gameObject.AddComponent<DamageRecorder>());

            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 20f), Projectiles) as Grenade;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(grenade.gameObject.activeSelf, "The charge leaves through its owner's hull without detonating.");
            Assert.IsNull(FindActiveWave());
        }

        [UnityTest]
        public IEnumerator OwnerFire_DetonatesTheCharge()
        {
            var weapon = MountWeapon(out var shooter);
            var lasers = Mount<Lasers>(LasersPrefabPath, shooter.gameObject);
            var heading = Plane(0f, 1f);

            var grenade = weapon.Fire(weapon.firePoint.position + heading * 20f, Projectiles) as Grenade;
            var bolt = lasers.Fire(weapon.firePoint.position + heading * 20f, Projectiles);
            Assert.IsNotNull(bolt, "The owner's laser fired.");

            // Park the owner's own bolt where the coasting charge ends a step; anywhere else it can tunnel past.
            var boltBody = bolt.GetComponent<Rigidbody>();
            var boltSpot = grenade.transform.position + heading * (2f * grenade.LaunchSpeed * Time.fixedDeltaTime);
            bolt.transform.position = boltSpot;
            boltBody.position = boltSpot;
            boltBody.linearVelocity = Vector3.zero;

            yield return StepUntilGone(grenade, 10);

            Assert.IsFalse(grenade.gameObject.activeSelf, "The owner's own fire pops the charge early.");
            Assert.IsFalse(bolt.gameObject.activeSelf, "The bolt hit the charge rather than passing through it.");
            Assert.IsNotNull(FindActiveWave(), "Popping it still makes the full wave.");
        }

        [Test]
        public void Grenade_ShotBeforeArming_DetonatesImmediately()
        {
            var weapon = MountWeapon(out _);
            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 20f), Projectiles) as Grenade;

            grenade.TakeDamage(Shot(grenade.transform.position));

            Assert.IsFalse(grenade.gameObject.activeSelf, "A shot charge detonates on the spot.");
            Assert.IsNotNull(FindActiveWave(), "The full wave still happens.");
        }

        [UnityTest]
        public IEnumerator Wave_HitsEverythingOnce_ShooterIncluded_WithRimFalloff()
        {
            var weapon = MountWeapon(out var shooter);
            var shooterRecorder = shooter.gameObject.AddComponent<DamageRecorder>();
            shooter.gameObject.AddComponent<SphereCollider>().radius = 0.5f;
            DamageableColliderRegistration.Register(shooterRecorder);

            var origin = weapon.firePoint.position;
            var near = CreateTarget(origin + Plane(0f, 3f), "NearTarget");
            var far = CreateTarget(origin + Plane(0f, 9f), "FarTarget");

            var grenade = weapon.Fire(origin + Plane(0f, -20f), Projectiles) as Grenade;
            grenade.TakeDamage(Shot(origin));
            var wave = FindActiveWave();
            yield return SweepFullWave();

            Assert.Greater(near.TotalDamage, 0f, "The wave reached the near target.");
            Assert.Greater(far.TotalDamage, 0f, "The wave reached the far target.");
            Assert.Greater(near.TotalDamage, far.TotalDamage,
                "Damage falls off toward the rim: nearer targets are hit by a younger, stronger frontier.");
            Assert.Greater(shooterRecorder.TotalDamage, 0f,
                "No friendly exemption — the shooter eats their own wave when they fail to outrun it.");
            Assert.IsFalse(wave.gameObject.activeSelf, "The spent wave returned to the pool.");
        }

        [UnityTest]
        public IEnumerator Wave_PushesAtTheHullPoint_SpinningAClippedLongHull_NotASquareOnSphere_NorItsBroadphaseVolume()
        {
            var weapon = MountWeapon(Plane(60f, 60f));
            var origin = weapon.firePoint.position;

            // A long hull lying across the blast's radial line, clipped near one end.
            var hull = new GameObject("LongHull") { layer = LayerIds.Ship };
            spawned.Add(hull);
            hull.transform.SetPositionAndRotation(origin + Plane(3f, 4f), GamePlane.Rotation);
            hull.AddComponent<BoxCollider>().size = new Vector3(0.5f, 8f, 0.5f);
            // An asteroid-style broadphase sphere around the hull: the wave must push the hull, not this volume.
            var broadphase = hull.AddComponent<SphereCollider>();
            broadphase.isTrigger = true;
            broadphase.radius = 4.5f;
            DamageableColliderRegistration.Register(hull.AddComponent<DamageRecorder>());
            var hullBody = AddBody(hull.transform);

            var sphereBody = AddBody(CreateTarget(origin + Plane(-4f, 0f), "Sphere"));
            hullBody.mass = sphereBody.mass = 800f;

            var grenade = weapon.Fire(origin + Plane(0f, -20f), Projectiles) as Grenade;
            grenade.TakeDamage(Shot(origin));
            yield return SweepFullWave();

            Assert.Greater(hullBody.linearVelocity.magnitude, 0.1f, "The wave shoves the hull.");
            Assert.Greater(Mathf.Abs(Vector3.Dot(hullBody.angularVelocity, GamePlane.Normal)), 0.1f,
                "Pushed off its centre of mass, the hull spins — the spin is the impulse's offset, nothing scripted.");
            Assert.Greater(sphereBody.linearVelocity.magnitude, 0.1f, "The wave shoves the sphere.");
            Assert.Less(sphereBody.angularVelocity.magnitude, 0.01f,
                "A push through the centre of mass spins nothing.");
        }

        [UnityTest]
        public IEnumerator Implosion_PullsWhatTheWaveWouldPushTowardTheCentre()
        {
#if UNITY_EDITOR
            var key = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(ImplosionPath);
            Assert.IsNotNull(key, ImplosionPath);
            var weapon = MountWeapon(Plane(-60f, 60f));
            weapon.Behaviours.Set(new[] { key });
            var origin = weapon.firePoint.position;
            var reach = weapon.BlastRadius * 1.9f;
            var ship = AddBody(CreateTarget(origin + Plane(4f, 0f), "Ship"));
            var rock = AddBody(CreateRock(origin + Plane(0f, 5f)));
            var rimRecorder = CreateTarget(origin + Plane(1f, 0f) * (reach * 0.88f), "RimShip");
            var rim = AddBody(rimRecorder);
            ship.mass = rock.mass = rim.mass = 800f;

            var grenade = weapon.Fire(origin + Plane(0f, -20f), Projectiles) as Grenade;
            grenade.TakeDamage(Shot(origin));
            var wave = weapon.LiveTransients.OfType<ConcussionWave>().Single();
            Assert.That(wave.MaxRadius, Is.EqualTo(reach).Within(1e-4f));
            yield return SweepFullWave();

            Assert.Less(Vector3.Dot(ship.linearVelocity, Plane(1f, 0f)), -0.1f, "the ship is pulled toward the blast");
            Assert.Less(Vector3.Dot(rock.linearVelocity, Plane(0f, 1f)), -0.1f, "the rock is pulled toward the blast");
            Assert.Greater(rimRecorder.TotalDamage, 0f, "the widened ring reaches a ship near its outer rim");
            Assert.Less(Vector3.Dot(rim.linearVelocity, Plane(1f, 0f)), -5f, "a ship near the outer rim is yanked inward");
#else
            Assert.Ignore("Requires Unity Editor assets.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Implosion_DoesNotCutEngines()
        {
            yield return CheckEngines(true);
        }

        [UnityTest]
        public IEnumerator NormalConcussion_DoesNotCutEngines()
        {
            yield return CheckEngines(false);
        }

        private IEnumerator CheckEngines(bool implosion)
        {
            var shooter = SpawnShip(Plane(-40f, 40f), 0);
            var weapon = Mount<Grenades>(GrenadesPrefabPath, shooter.gameObject);
            if (implosion) weapon.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(ImplosionPath) });
            var origin = weapon.firePoint.position;
            var enemy = SpawnShip(origin + Plane(5f, 0f), 1);
            var ally = SpawnShip(origin + Plane(-5f, 0f), 0);
            var before = enemy.Damage.Health.CurrentValue + enemy.Damage.Shield.CurrentValue;

            Physics.SyncTransforms();
            var charge = (Grenade)weapon.Fire(origin + Plane(0f, 20f), Projectiles);
            Assert.IsNotNull(charge);
            charge.TakeDamage(Shot(origin));
            for (var i = 0; i < 20; i++)
                yield return new WaitForFixedUpdate();

            var after = enemy.Damage.Health.CurrentValue + enemy.Damage.Shield.CurrentValue;
            Assert.Less(after, before, "the wave reached the enemy");
            Assert.IsFalse(enemy.Status.Has(Ships.Status.StatusEffect.EnginesOut));
            Assert.IsFalse(shooter.Status.Has(Ships.Status.StatusEffect.EnginesOut));
            Assert.IsFalse(ally.Status.Has(Ships.Status.StatusEffect.EnginesOut));
        }

        private Ships.Ship SpawnShip(Vector3 position, int team)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), position, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(team, 0, Projectiles);
            return ship;
        }

        [UnityTest]
        public IEnumerator Wave_ChainDetonatesAnotherCharge()
        {
            var weapon = MountWeapon(Plane(-60f, 60f));
            var origin = weapon.firePoint.position;

            var second = weapon.Fire(origin + Plane(0f, 20f), Projectiles) as Grenade;
            weapon.Reset();
            var first = weapon.Fire(origin + Plane(0f, -20f), Projectiles) as Grenade;
            first.TakeDamage(Shot(origin));

            yield return StepUntilGone(second, 20);

            Assert.IsFalse(second.gameObject.activeSelf, "The first wave swept the second charge and set it off.");
            Assert.AreEqual(2, Object.FindObjectsByType<ConcussionWave>(FindObjectsSortMode.None).Length,
                "Both charges produced waves.");
        }

        [UnityTest]
        public IEnumerator Wave_SweepsMoreTargetsThanTheQueryBuffer()
        {
            // 70 targets pins the query-regrow path: swept inner colliders would crowd a fixed 64-slot buffer.
            var weapon = MountWeapon(Plane(60f, -60f));
            var origin = weapon.firePoint.position;

            const int targetCount = 70;
            var targets = new List<DamageRecorder>(targetCount);
            for (var i = 0; i < targetCount; i++)
            {
                var angle = i * Mathf.PI * 2f / targetCount;
                var ring = 2f + i % 8;
                targets.Add(CreateTarget(origin + Plane(Mathf.Cos(angle) * ring, Mathf.Sin(angle) * ring), $"SwarmTarget{i}"));
            }

            var grenade = weapon.Fire(origin + Plane(0f, 20f), Projectiles) as Grenade;
            grenade.TakeDamage(Shot(origin));
            yield return SweepFullWave();

            for (var i = 0; i < targetCount; i++)
                Assert.Greater(targets[i].TotalDamage, 0f,
                    $"Target {i} was starved out of the sweep — every target inside the wave must be hit.");
        }

        [Test]
        public void Detonation_CascadesTheWaveIntoTheProjectileTracker_AndFlushReturnsIt()
        {
            var weapon = MountWeapon(out _);

            var grenade = weapon.Fire(weapon.firePoint.position + Plane(0f, 20f), Projectiles) as Grenade;
            Assert.AreEqual(1, Projectiles.ActiveCount, "the fired charge registers");

            grenade.TakeDamage(Shot(grenade.transform.position));
            var wave = FindActiveWave();
            Assert.IsNotNull(wave);
            Assert.AreEqual(1, Projectiles.ActiveCount,
                "the detonated charge deregisters and its announced wave registers in its place");

            Projectiles.ReturnAllToPool();
            Assert.AreEqual(0, Projectiles.ActiveCount);
            Assert.IsFalse(wave.gameObject.activeSelf, "the flush returned the mid-sweep wave to its pool");
        }
    }
}
