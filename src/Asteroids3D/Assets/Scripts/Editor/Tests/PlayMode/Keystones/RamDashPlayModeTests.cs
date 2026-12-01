#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Damage;
using Game;
using Game.Player;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Mods;
using Ships.Registry;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class RamDashPlayModeTests : PlayModeWorldFixture
    {
        private const string BulwarkPath = "Assets/Prefabs/Ships/Bulwark.prefab";
        private const string VanguardPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const string BatteringRamPath = "Assets/Settings/Ships/Keystones/Mods/BatteringRam.asset";
        private const float RockScale = 1.65f;
        private const int MaxSteps = 60;

        private static readonly Vector3 Nose = GamePlane.PlaneDirToWorld(Vector2.up);

        private readonly List<GameObject> spawned = new();
        private Ship bulwark;
        private Ship target;
        private RamDash ram;
        private RamImpactFeel feel;

        public override void TearDown()
        {
            if (feel) Object.DestroyImmediate(feel);
            ShipTestFactory.DestroyShip(bulwark);
            ShipTestFactory.DestroyShip(target);
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator LighterRock_Shatters_AndTheContactLeavesTheBulwarkUntouched()
        {
            yield return SpawnBulwark();
            var fragments = 0;
            var rock = SpawnRock(Nose * 5f, mass: 1000f, onFragment: () => fragments++);
            var health = bulwark.Damage.Health.CurrentValue;
            var shield = bulwark.Damage.Shield.CurrentValue;

            yield return RamUntilResolved();

            Assert.That(rock.Damage.Health, Is.LessThanOrEqualTo(0f), "a rock lighter than the Bulwark breaks");
            Assert.That(fragments, Is.GreaterThan(0), "and leaves the Bulwark in its debris");
            Assert.That(bulwark.Damage.Health.CurrentValue, Is.EqualTo(health), "the contact step is immune");
            Assert.That(bulwark.Damage.Shield.CurrentValue, Is.EqualTo(shield));
            Assert.That(ram.PaidActivations, Is.EqualTo(1), "breaking a rock pays");
        }

        [UnityTest]
        public IEnumerator HeavierRock_StopsTheBulwark_AndBothStayIntact()
        {
            yield return SpawnBulwark();
            var massScale = new SerializedObject(ram).FindProperty("massScale").floatValue;
            var rock = SpawnRock(Nose * 5f, mass: 20000f * massScale, onFragment: null);
            var health = bulwark.Damage.Health.CurrentValue;
            var shield = bulwark.Damage.Shield.CurrentValue;

            yield return RamUntilResolved();
            for (var i = 0; i < 5; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(rock.gameObject.activeSelf && rock.Damage.Health > 0f, Is.True, "a heavier rock survives");
            Assert.That(bulwark.Damage.Health.CurrentValue, Is.EqualTo(health), "the bounce costs nothing");
            Assert.That(bulwark.Damage.Shield.CurrentValue, Is.EqualTo(shield));
            Assert.That(Vector3.Dot(bulwark.Rigidbody.linearVelocity, Nose), Is.LessThan(2f), "the rock stopped the ram");
            Assert.That(ram.PaidActivations, Is.EqualTo(0), "a bounce does not pay");
        }

        [UnityTest]
        public IEnumerator BatteringRam_ShattersARockTwiceTheRammingMass_ThatStopsTheRamWithoutIt([Values] bool held)
        {
            yield return SpawnBulwark();
            if (held) ram.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(BatteringRamPath) });
            var massScale = new SerializedObject(ram).FindProperty("massScale").floatValue;
            var rock = SpawnRock(Nose * 5f, mass: 2f * bulwark.Rigidbody.mass * massScale, onFragment: null);
            var batteredThrough = 0;
            ram.BatteredThrough += _ => batteredThrough++;

            yield return RamUntilResolved();

            Assert.That(rock.Damage.Health <= 0f, Is.EqualTo(held),
                held ? "Battering ram breaks a rock up to three times the ramming mass" : "without it the rock survives");
            Assert.That(ram.PaidActivations, Is.EqualTo(held ? 1 : 0));
            Assert.That(batteredThrough, Is.EqualTo(held ? 1 : 0), "breaking through shakes the camera");
        }

        [UnityTest]
        public IEnumerator Ship_TakesRamDamageScaledByTheHit_CreditedToTheBulwark_Once()
        {
            yield return SpawnBulwark();
            target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), Nose * 4.5f, GamePlane.PlanePose(GamePlane.Normal, -Nose));
            target.Initialize(1, 0, Projectiles);
            var impacts = new List<Vector3>();
            ram.Contacted += impacts.Add;
            var hits = new List<AppliedDamage>();
            target.Damage.OnDamaged += hits.Add;
            yield return new WaitForFixedUpdate();

            yield return RamUntilResolved();
            for (var i = 0; i < 10; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(impacts, Is.EqualTo(new[] { ram.LastHitPoint }));
            Assert.That(hits, Has.Count.EqualTo(1), "one ram, one hit");
            Assert.That(hits[0].Info.Kind, Is.EqualTo(DamageKind.Collision));
            Assert.That(hits[0].Info.AttackerId, Is.EqualTo(bulwark.Id), "the ram carries the Bulwark's id");
            Assert.That(hits[0].Info.Amount, Is.InRange(ram.ShipDamage, ram.ShipDamage * 1.6f),
                "a centred ram deals at least a full hit");
            Assert.That(Vector3.Dot(target.Rigidbody.linearVelocity, Nose), Is.GreaterThan(5f),
                "the ram knocks the target back");
            Assert.That(ram.PaidActivations, Is.EqualTo(1), "landing on a ship pays");
        }

        [UnityTest]
        public IEnumerator ShipHit_ForwardBrakeLeavesSidewaysMotionTargetShoveAndDamageIntact()
        {
            feel = ScriptableObject.CreateInstance<RamImpactFeel>();
            var samples = new List<(Vector3 self, Vector3 target, float damage)>();
            foreach (var brake in new[] { 0f, .8f })
            {
                yield return SpawnBulwark();
                feel.forwardBrake = brake;
                SetReference(ram, "impactFeel", feel);
                target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), Nose * 4.5f,
                    GamePlane.PlanePose(GamePlane.Normal, -Nose));
                target.Initialize(1, 0, Projectiles);
                var hits = new List<AppliedDamage>();
                target.Damage.OnDamaged += hits.Add;
                yield return new WaitForFixedUpdate();
                yield return RamUntilResolved(strafeSpeed: 1.5f);
                Assert.That(hits, Has.Count.EqualTo(1));
                samples.Add((bulwark.Rigidbody.linearVelocity, target.Rigidbody.linearVelocity, hits[0].Info.Amount));
                ShipTestFactory.DestroyShip(bulwark);
                ShipTestFactory.DestroyShip(target);
                yield return null;
            }

            var control = samples[0];
            var trial = samples[1];
            var controlForward = Vector3.Dot(control.self, Nose);
            Assert.That(controlForward, Is.GreaterThan(1f));
            Assert.That(Vector3.Dot(trial.self, Nose), Is.EqualTo(.2f * controlForward).Within(.05f));
            var sideways = Vector3.ProjectOnPlane(control.self, Nose);
            Assert.That(sideways.magnitude, Is.GreaterThan(.1f));
            Assert.That(Vector3.Distance(Vector3.ProjectOnPlane(trial.self, Nose), sideways), Is.LessThan(.05f));
            Assert.That(Vector3.Dot(control.target, Nose), Is.GreaterThan(5f));
            Assert.That(Vector3.Distance(trial.target, control.target), Is.LessThan(.05f));
            Assert.That(trial.damage, Is.EqualTo(control.damage).Within(.01f));
        }

        [UnityTest]
        public IEnumerator PlayerRam_StopsBothShipsAtVisibleContact_ThenReleasesRecoil([Values] bool visible)
        {
            yield return SpawnBulwark();
            target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), Nose * 4.5f, GamePlane.PlanePose(GamePlane.Normal, -Nose));
            target.Initialize(1, 0, Projectiles);

            var observer = TestAssets.NewObserverCam();
            spawned.Add(observer.gameObject);
            observer.SetSubject(bulwark.transform, bulwark.Rigidbody, newHull: bulwark);
            var center = visible ? Vector2.zero : new Vector2(500f, 0f);
            observer.transform.position = GamePlane.PlanePointToWorld(center) - GamePlane.Normal * 10f;
            observer.SetManualCenter(center);
            var clock = new ClockStops();
            double contactTime = 0;
            ram.Contacted += _ => contactTime = Time.realtimeSinceStartupAsDouble;
            feel = ScriptableObject.CreateInstance<RamImpactFeel>();
            using var stop = new RamHitStop(ram, observer, clock, feel);
            var stoppedAtContact = false;
            ram.Contacted += _ => stoppedAtContact = clock.Stopped;

            bulwark.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            bulwark.Movement.Drive(default);
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (ram.Hits == 0 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(ram.Hits, Is.EqualTo(1));
            Assert.That(stoppedAtContact, Is.EqualTo(visible));
            if (!visible) yield break;

            var fixedAtHit = Time.fixedTimeAsDouble;
            var rammerAtHit = bulwark.Rigidbody.position;
            var targetAtHit = target.Rigidbody.position;
            Assert.That(clock.Stopped, Is.True);
            while (clock.Stopped && Time.realtimeSinceStartupAsDouble < deadline)
            {
                Assert.That(Time.fixedTimeAsDouble, Is.EqualTo(fixedAtHit));
                Assert.That(bulwark.Rigidbody.position, Is.EqualTo(rammerAtHit));
                Assert.That(target.Rigidbody.position, Is.EqualTo(targetAtHit));
                yield return null;
            }
            Assert.That(clock.Stopped, Is.False);
            Assert.That(Time.realtimeSinceStartupAsDouble - contactTime, Is.GreaterThanOrEqualTo(.09));

            for (var i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(Time.fixedTimeAsDouble, Is.GreaterThan(fixedAtHit));
            Assert.That(Vector3.Dot(target.Rigidbody.position - targetAtHit, Nose), Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator Ram_LandsWhenTheHullsTouch_BeforeTheBumpersMeet()
        {
            yield return SpawnBulwark();
            target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), Nose * 4.5f, GamePlane.PlanePose(GamePlane.Normal, -Nose));
            target.Initialize(1, 0, Projectiles);
            float? gapAtHit = null;
            target.Damage.OnDamaged += _ => gapAtHit ??= Vector3.Distance(bulwark.Rigidbody.position, target.Rigidbody.position);
            yield return new WaitForFixedUpdate();

            yield return RamUntilResolved();

            Assert.That(gapAtHit, Is.Not.Null, "the ram landed");
            Assert.That(gapAtHit.Value, Is.GreaterThan(BumperRadius(bulwark) + BumperRadius(target)),
                "the hit lands on hull contact, before the bumpers touch");
        }

        [UnityTest]
        public IEnumerator Brace_AbsorbsAFrontalHit_DuringTheBrake()
        {
            yield return SpawnBulwark();
            bulwark.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(ram.Braking, Is.True, "the ram is braking");

            var centre = bulwark.Rigidbody.worldCenterOfMass;
            Assert.That(Lost(centre + Nose * 5f), Is.EqualTo(0f).Within(1e-3f), "a hit ahead of the nose is absorbed");
            Assert.That(ram.BracedHits, Is.EqualTo(1), "the brace's tell hears of it");
            Assert.That(Lost(centre - Nose * 5f), Is.EqualTo(20f).Within(1e-3f), "a hit from behind is not");

            float Lost(Vector3 point)
            {
                var shield = bulwark.Damage.Shield.CurrentValue;
                var hull = bulwark.Damage.Health.CurrentValue;
                bulwark.Damage.TakeDamage(new DamageInfo(20f, DamageKind.Laser, ShipId.Invalid, 0f, Vector3.zero, point));
                return (shield - bulwark.Damage.Shield.CurrentValue) + (hull - bulwark.Damage.Health.CurrentValue);
            }
        }

        [UnityTest]
        public IEnumerator RamIntoAShip_DoesNotPin_TheShipsSeparate()
        {
            yield return SpawnBulwark();
            target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), Nose * 4.5f, GamePlane.PlanePose(GamePlane.Normal, -Nose));
            target.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            var contactRange = BumperRadius(bulwark) + BumperRadius(target) + 0.5f;

            yield return RamUntilResolved();
            var longestRun = 0;
            var run = 0;
            for (var i = 0; i < 100; i++)
            {
                bulwark.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
                run = Vector3.Distance(bulwark.Rigidbody.position, target.Rigidbody.position) < contactRange ? run + 1 : 0;
                longestRun = Mathf.Max(longestRun, run);
            }

            Assert.That(longestRun * Time.fixedDeltaTime, Is.LessThan(0.5f), "the ram is a hit, not a sustained push");
        }

        private IEnumerator SpawnBulwark()
        {
            bulwark = Object.Instantiate(TestAssets.Load<Ship>(BulwarkPath), Vector3.zero, GamePlane.PlanePose(GamePlane.Normal, Nose));
            bulwark.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            ram = bulwark.Keystone as RamDash;
            Assert.That(ram, Is.Not.Null, "Bulwark carries the ram");
        }

        private IEnumerator RamUntilResolved(float strafeSpeed = 0f)
        {
            bulwark.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            for (var i = 0; i < MaxSteps && ram.Braking; i++)
            {
                bulwark.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(ram.RamLive, Is.True, "the launch armed the ram");
            if (strafeSpeed != 0f) bulwark.Rigidbody.linearVelocity += GamePlane.Right * strafeSpeed;
            for (var i = 0; i < MaxSteps && ram.RamLive; i++)
            {
                bulwark.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(ram.RamLive, Is.False, "the ram resolved");
            Assert.That(ram.Blocks(new DamageInfo(10f, DamageKind.Collision, default, 0f, Vector3.zero, Vector3.zero)), Is.False,
                "collision immunity ends with the ram");
        }

        private AsteroidController SpawnRock(Vector3 at, float mass, System.Action onFragment)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var holder = new GameObject("Asteroid spawner");
            spawned.Add(holder);
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            if (onFragment != null) spawner.OnFragmentSpawned += _ => onFragment();
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));

            var info = settings.meshInfos[0];
            var attributes = new AsteroidAttributes(info, 0, mass, RockScale, Vector3.zero, Vector3.zero);
            var rock = spawner.Spawn(new Pose(at, Quaternion.identity), attributes, 713);
            Assert.That(rock.Mass, Is.EqualTo(mass));
            return rock;
        }

        private static float BumperRadius(Ship ship)
        {
            var bumper = ship.GetComponentInChildren<SphereCollider>();
            var scale = bumper.transform.lossyScale;
            return bumper.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
