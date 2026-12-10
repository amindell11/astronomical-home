#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Cameras;
using Cameras.Shake;
using Combat.Projectiles.Shake;
using Combat.Projectiles.Visual;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using Movement;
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
        private ObserverCam cam;
        private float savedTimeScale;
        private float savedCaptureDelta;
        private float savedShakeScale;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            savedTimeScale = Time.timeScale;
            savedCaptureDelta = Time.captureDeltaTime;
            savedShakeScale = CameraSettings.ShakeScale;
            CameraSettings.ShakeScale = 1f;
        }

        [TearDown]
        public override void TearDown()
        {
            Time.timeScale = savedTimeScale;
            Time.captureDeltaTime = savedCaptureDelta;
            CameraSettings.ShakeScale = savedShakeScale;
            if (cam) Object.DestroyImmediate(cam.gameObject);
            cam = null;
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
        public IEnumerator SlugHit_ShakesCameraAndHoldsFrameOnShipHit_WithoutHoldingOnAsteroidHit()
        {
            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            var profile = ImpactProfile(gun);
            var gap = Mathf.Min(6f, profile.outerRadius * 0.5f);
            Assert.Greater(gap, 0f, "CannonImpactShake reaches a target in front of the muzzle");

            cam = TestAssets.NewObserverCam();
            Assert.IsNotNull(cam);
            cam.GetComponent<ObserverCamInputHandler>().enabled = false;
            var anchor = new GameObject("Impact anchor");
            spawned.Add(anchor);

            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * gap, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);

            var impactCount = 0;
            shooter.Shake.Impacted += _ => impactCount++;
            var shook = false;
            anchor.transform.position = gun.FireOrigin;
            cam.SetSubject(anchor.transform);
            yield return null;

            Assert.IsNotNull(gun.Fire(target.transform.position, Projectiles));
            yield return UntilHit(gun, gap, () =>
            {
                if (cam.ShakeLayerCount >= 1) shook = true;
                return impactCount > 0;
            });
            Assert.IsTrue(shook, "a ship hit shakes the camera");
            Assert.AreEqual(1, impactCount, "a ship hit holds the shooter's frame");

            if (target) target.gameObject.SetActive(false);
            impactCount = 0;
            cam.enabled = false;
            cam.enabled = true;
            gun.Reset();

            var rock = SpawnRock(gun.FireOrigin + gun.FireDirection * 80f);
            yield return null;
            var at = gun.FireOrigin + gun.FireDirection * (rock.Radius + gap);
            rock.transform.position = at;
            rock.Rb.position = at;
            rock.Rb.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            anchor.transform.position = gun.FireOrigin + gun.FireDirection * gap;
            cam.SetSubject(anchor.transform);

            Assert.IsNotNull(gun.Fire(at, Projectiles));
            var sawShake = false;
            var travel = Vector3.Distance(gun.FireOrigin, at);
            var steps = Mathf.CeilToInt(travel / gun.ProjectileSpeed / Time.fixedDeltaTime) + 8;
            for (var i = 0; i < steps && !sawShake; i++)
            {
                yield return new WaitForFixedUpdate();
                if (cam.ShakeLayerCount >= 1) sawShake = true;
            }
            Assert.IsTrue(sawShake, "a rock hit shakes the camera");
            Assert.AreEqual(0, impactCount, "a rock hit does not hold the frame");
        }

        [UnityTest]
        public IEnumerator Fire_WithWeaponShake_RampsFromZeroAndPushesCameraAlongShot()
        {
            var prefab = TestAssets.Load<Cannons>(PrefabPath);
            var authored = prefab.GetComponent<WeaponShake>();
            Assert.IsNotNull(authored, "Cannon.prefab carries WeaponShake");
            using var serialized = new SerializedObject(authored);
            var profile = (CameraShakeProfile)serialized.FindProperty("profile").objectReferenceValue;
            Assert.IsNotNull(profile, "WeaponShake references a profile");
            Assert.AreEqual(0f, profile.envelope.Evaluate(0f), 1e-4f, "the envelope starts at 0");
            Assert.LessOrEqual(profile.Length, 0.25f, "the envelope settles within a quarter second");
            Assert.AreEqual(0f, profile.envelope.Evaluate(profile.Length), 1e-4f, "the envelope has settled at its end");
            var peak = 0f;
            const int samples = 24;
            for (var i = 1; i < samples; i++)
                peak = Mathf.Max(peak, profile.envelope.Evaluate(profile.Length * i / samples));
            Assert.Greater(peak, 0f, "the envelope peaks above 0");
            Assert.Less(profile.kick, 0f, "negative kick pushes the camera forward along the barrel");

            var shooter = MountCrimson();
            var gun = (Cannons)shooter.Weapons.Primary;
            cam = TestAssets.NewObserverCam();
            Assert.IsNotNull(cam);
            cam.GetComponent<ObserverCamInputHandler>().enabled = false;
            cam.SetSubject(shooter.transform, newShake: shooter.Shake);
            yield return null;

            var raises = 0;
            CameraShakeProfile raised = null;
            var direction = Vector2.zero;
            shooter.Shake.Raised += (_, fired, aimed) =>
            {
                raises++;
                raised = fired;
                direction = aimed;
            };

            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(1, raises, "the shot raises a shake on the shooter");
            Assert.AreSame(profile, raised);
            Assert.GreaterOrEqual(cam.ShakeLayerCount, 1, "the raised shake adds a layer");
            var back = -GamePlane.WorldDirToPlane(gun.FireDirection);
            Assert.Greater(Vector2.Dot(direction.normalized, back.normalized), 0.99f,
                "the layer pushes along the shot, so a negative kick moves the camera forward");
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

        [UnityTest]
        public IEnumerator Slug_Rolls3dMeshInFlight_AndClearsPressureHoopsOnReturn()
        {
            var gun = Spawn();
            var slug = gun.Fire(Ahead(gun), Projectiles);
            Assert.IsNotNull(slug);
            var live = slug.GetComponent<CannonSlugVisual>();
            Assert.IsNotNull(live);
            Transform pivot;
            ParticleSystem hoops;
            using (var serialized = new SerializedObject(live))
            {
                pivot = serialized.FindProperty("slugPivot").objectReferenceValue as Transform;
                hoops = serialized.FindProperty("pressureHoops").objectReferenceValue as ParticleSystem;
            }

            Assert.IsNotNull(pivot, "live slug pivot");
            Assert.IsNotNull(hoops, "live pressure hoops");
            Assert.IsTrue(hoops.isPlaying, "rings play in flight");
            var before = pivot.localRotation;
            var spun = false;
            for (var i = 0; i < 10 && !spun; i++)
            {
                yield return null;
                if (slug.gameObject.activeSelf)
                    spun = Quaternion.Angle(before, pivot.localRotation) > 0.5f;
            }

            Assert.IsTrue(slug.gameObject.activeSelf, "the slug stays in flight while it rolls");
            Assert.IsTrue(spun, "the slug mesh rolls in flight");
            slug.ReturnToPoolImmediate();
            Assert.IsFalse(hoops.isPlaying, "rings stop when the slug returns");
            Assert.AreEqual(0, hoops.particleCount);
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

        private static CameraShakeProfile ImpactProfile(Cannons gun)
        {
            var shake = gun.projectilePrefab.GetComponent<ProjectileImpactShake>();
            Assert.IsNotNull(shake, "CannonSlug carries ProjectileImpactShake");
            using var serialized = new SerializedObject(shake);
            Assert.IsTrue(serialized.FindProperty("holdFrameOnShipHit").boolValue, "ship hits hold the frame");
            var profile = (CameraShakeProfile)serialized.FindProperty("profile").objectReferenceValue;
            Assert.IsNotNull(profile, "ProjectileImpactShake references CannonImpactShake");
            return profile;
        }

        private static IEnumerator UntilHit(Cannons gun, float distance, System.Func<bool> hit)
        {
            var steps = Mathf.CeilToInt(distance / gun.ProjectileSpeed / Time.fixedDeltaTime) + 8;
            for (var i = 0; i < steps && !hit(); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(hit(), "the slug reached its target");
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
