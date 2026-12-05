#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using Movement;
using NUnit.Framework;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class CannonPlayModeTests : PlayModeWorldFixture
    {
        private const string PrefabPath = "Assets/Prefabs/Weapons/Cannon.prefab";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";

        private readonly List<GameObject> spawned = new();
        private float savedTimeScale;
        private float savedCaptureDelta;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            savedTimeScale = Time.timeScale;
            savedCaptureDelta = Time.captureDeltaTime;
        }

        [TearDown]
        public override void TearDown()
        {
            Time.timeScale = savedTimeScale;
            Time.captureDeltaTime = savedCaptureDelta;
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [Test]
        public void Fire_LaunchesOneSlugAndStartsTheCooldown()
        {
            var gun = Spawn();
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(1, Projectiles.ActiveCount);
            Assert.IsNull(gun.Fire(Ahead(gun), Projectiles));
        }

        [UnityTest]
        public IEnumerator Fire_KicksTheShooterBackAlongTheBarrel()
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Cannons>(PrefabPath), null);
            var gun = (Cannons)shooter.Weapons.Primary;

            // Start zeros the hull; the kick has to land after that.
            yield return null;
            var body = shooter.Body;
            body.linearVelocity = Vector3.zero;
            var back = -gun.FireDirection;
            var before = Vector3.Dot(body.linearVelocity, back);

            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            yield return new WaitForFixedUpdate();

            var expected = gun.Recoil / body.mass;
            Assert.Greater(expected, 0f);
            Assert.AreEqual(before + expected, Vector3.Dot(body.linearVelocity, back), expected * 0.05f);
        }

        [UnityTest]
        public IEnumerator Slug_ShovesAShipAtTheContactPoint()
        {
            var gun = MountedGun(Vector3.zero);
            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * 6f, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);
            yield return null;

            Assert.IsFalse(target.Rigidbody.isKinematic);
            yield return ShovedAlongTheShot(gun, target.Rigidbody, target.transform.position);
        }

        [UnityTest]
        public IEnumerator Slug_ShovesAnAsteroidAtTheContactPoint()
        {
            var gun = MountedGun(Vector3.zero);
            yield return null;
            var rock = SpawnRock(gun.FireOrigin + gun.FireDirection * 80f);
            var at = gun.FireOrigin + gun.FireDirection * (rock.Radius + 6f);
            rock.transform.position = at;
            rock.Rb.position = at;
            rock.Rb.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return null;

            Assert.IsFalse(rock.Rb.isKinematic);
            Assert.IsTrue(rock.gameObject.activeInHierarchy, "the rock is still there to shove");
            yield return ShovedAlongTheShot(gun, rock.Rb, rock.transform.position);
        }

        [Test]
        public void HoldTrigger_FiresOnlyInsideRangeAndAngle_AndWhileReady()
        {
            var gun = Spawn();
            Assert.IsTrue(gun.HoldTrigger(Target(0f, gun.FireRange * 0.5f)), "Inside range and angle, ready.");
            Assert.IsFalse(gun.HoldTrigger(Target(gun.FireAngleTolerance + 1f, gun.FireRange * 0.5f)),
                "Outside the aim tolerance, it holds.");
            Assert.IsFalse(gun.HoldTrigger(Target(0f, gun.FireRange + 1f)), "Past fire distance, it holds.");

            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.IsFalse(gun.HoldTrigger(Target(0f, gun.FireRange * 0.5f)), "On cooldown, it holds.");
        }

        [Test]
        public void AimPoint_LeadsAMovingTarget()
        {
            var gun = Spawn();
            var sideways = new Vector2(2f, 0f);
            Assert.Greater(gun.ProjectileSpeed, sideways.magnitude, "a lead needs a slug faster than the target");

            var pose = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var targetPos = new Vector2(0f, 30f);
            var aim = gun.AimPoint(in pose, targetPos, sideways);
            Assert.Greater(aim.x, targetPos.x, "the lead sits on the side the target is moving toward");
        }

        private IEnumerator ShovedAlongTheShot(Cannons gun, Rigidbody body, Vector3 aimAt)
        {
            var along = gun.FireDirection;
            var before = Vector3.Dot(body.linearVelocity, along);
            Assert.IsNotNull(gun.Fire(aimAt, Projectiles));
            var steps = Mathf.CeilToInt(Vector3.Distance(gun.FireOrigin, aimAt) / gun.ProjectileSpeed / Time.fixedDeltaTime) + 5;
            for (var step = 0; step < steps && Vector3.Dot(body.linearVelocity, along) <= before; step++)
                yield return new WaitForFixedUpdate();
            Assert.Greater(Vector3.Dot(body.linearVelocity, along), before, "the hit pushed the target along the shot");
        }

        private Cannons MountedGun(Vector3 at)
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Cannons>(PrefabPath), null);
            return (Cannons)shooter.Weapons.Primary;
        }

        private AsteroidController SpawnRock(Vector3 at)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var holder = new GameObject("Asteroid spawner");
            spawned.Add(holder);
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));
            var info = settings.meshInfos[0];
            return spawner.Spawn(new Pose(at, Quaternion.identity),
                new AsteroidAttributes(info, 0, 20000f, 12f, Vector3.zero, Vector3.zero), 713);
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private Cannons Spawn()
        {
            var prefab = TestAssets.Load<Cannons>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var gun = Object.Instantiate(prefab, Vector3.zero, GamePlane.Rotation);
            spawned.Add(gun.gameObject);
            return gun;
        }

        private static Vector3 Ahead(WeaponComponent gun) => gun.FireOrigin + gun.FireDirection * 10f;

        private static TargetingContext Target(float angle, float distance = 10f) => new()
        {
            distanceToTarget = distance,
            angleToTarget = angle,
            hasLineOfSight = true,
        };
    }
}
#endif
