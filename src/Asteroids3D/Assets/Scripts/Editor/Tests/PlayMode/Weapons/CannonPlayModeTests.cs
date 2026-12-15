#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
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

        [TearDown]
        public override void TearDown()
        {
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

        [UnityTest]
        public IEnumerator Fire_StallsThrustersBriefly_ThenRestoresThrust()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            yield return null;

            var body = shooter.Body;
            body.linearVelocity = Vector3.zero;
            var back = -gun.FireDirection;
            shooter.Movement.Drive(new FlightInput { thrust = 1f });
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.IsTrue(shooter.Weapons.ThrustersStalled);

            var expected = gun.Recoil / body.mass;
            Assert.Greater(expected, 0f, "the gun kicks");
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(expected, Vector3.Dot(body.linearVelocity, back), expected * 0.05f,
                "forward thrust did not eat the backward recoil while thrusters were stalled");

            var steps = Mathf.CeilToInt(gun.ThrustStall / Time.fixedDeltaTime) + 2;
            for (var i = 1; i < steps; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(shooter.Weapons.ThrustersStalled);

            var beforeResume = Vector3.Dot(body.linearVelocity, back);
            shooter.Movement.Drive(new FlightInput { thrust = 1f });
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.Less(Vector3.Dot(body.linearVelocity, back), beforeResume - 0.1f,
                "forward thrust resumes once the stall ends");
        }

        [UnityTest]
        public IEnumerator Fire_PausesFlightAssistBriefly_ThenResumes()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            yield return null;

            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.IsTrue(shooter.Weapons.AssistPaused);
            Assert.IsTrue(shooter.Weapons.Context.AssistPaused);

            var steps = Mathf.CeilToInt(gun.AssistPause / Time.fixedDeltaTime) + 2;
            for (var i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(shooter.Weapons.AssistPaused);
            Assert.IsFalse(shooter.Weapons.Context.AssistPaused);
        }

        [UnityTest]
        public IEnumerator Fire_WhileBackingAtTopSpeed_AllowsRecoilOverspeed()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            yield return null;

            var body = shooter.Body;
            var back = -gun.FireDirection;
            body.linearVelocity = back * shooter.MaxSpeed;
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            yield return new WaitForFixedUpdate();

            Assert.Greater(Vector3.Dot(body.linearVelocity, back), shooter.MaxSpeed + 1f);
            Assert.Greater(body.maxLinearVelocity, shooter.MaxSpeed);
            var raised = body.maxLinearVelocity;
            for (var i = 0; i < 6; i++)
                yield return new WaitForFixedUpdate();
            Assert.Less(body.maxLinearVelocity, raised, "the raised cap bleeds back down");
            Assert.GreaterOrEqual(body.maxLinearVelocity, shooter.MaxSpeed);
        }

        [UnityTest]
        public IEnumerator SlugHit_HoldsTheShootersFrame_OnAShip_NotOnARock()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            var held = 0;
            shooter.Shake.Impacted += _ => held++;
            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * 6f, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);
            yield return null;
            yield return FireUntilHit(gun, target.transform.position);
            Assert.AreEqual(1, held, "a ship hit");

            target.gameObject.SetActive(false);
            gun.Reset();
            var rock = SpawnRock(gun.FireOrigin + gun.FireDirection * 80f);
            yield return null;
            var at = gun.FireOrigin + gun.FireDirection * (rock.Radius + 6f);
            rock.transform.position = at;
            rock.Rb.position = at;
            rock.Rb.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return FireUntilHit(gun, at);
            Assert.AreEqual(1, held, "a rock hit adds none");
        }

        [Test]
        public void Fire_ShakesTheShootersViewOnce_BackAlongTheBarrel()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            var kicks = new List<Vector2>();
            shooter.Shake.Raised += (_, _, direction) => kicks.Add(direction);

            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));

            Assert.AreEqual(1, kicks.Count);
            var back = -GamePlane.WorldDirToPlane(gun.FireDirection);
            Assert.Less(Vector2.Angle(kicks[0], back), 5f);
        }

        [Test]
        public void Fire_TriggersMuzzleVfx_AndHonorsPresentationToggle()
        {
            var gun = Spawn();
            var before = ActiveFlashes();
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            var flashed = NewFlashes(before);
            Assert.AreEqual(1, flashed.Count, "one muzzle flash per shot");
            Assert.IsTrue(flashed[0].gameObject.activeInHierarchy, "the muzzle flash is live");
            Assert.Less(Vector3.Distance(flashed[0].transform.position, gun.FireOrigin), 1.25f,
                "the flash sits on the muzzle");

            gun.GetComponent<WeaponMuzzleVfx>().ApplyPresentation(false);
            gun.Reset();
            var hidden = ActiveFlashes();
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles), "the gun still fires with the flash hidden");
            Assert.AreEqual(0, NewFlashes(hidden).Count, "a hidden muzzle spawns no flash");
        }

        private static List<PooledVFX> ActiveFlashes() =>
            new(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None));

        private static List<PooledVFX> NewFlashes(List<PooledVFX> before)
        {
            var known = new HashSet<PooledVFX>(before);
            var added = new List<PooledVFX>();
            foreach (var flash in ActiveFlashes())
                if (!known.Contains(flash)) added.Add(flash);
            return added;
        }

        private IEnumerator FireUntilHit(Cannons gun, Vector3 at)
        {
            var slug = gun.Fire(at, Projectiles);
            Assert.IsNotNull(slug);
            var hit = false;
            slug.Hit += (_, _) => hit = true;
            for (var step = 0; step < 100 && !hit; step++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(hit, "test premise: the slug reaches its target");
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

        private Ship MountCrimson()
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Cannons>(PrefabPath), null);
            return shooter;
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
