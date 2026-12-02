#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Asteroids.Visual;
using Damage;
using NUnit.Framework;
using Ships.Registry;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.AsteroidLifecycle
{
    [Category("Asteroids")]
    public sealed class FragmentSettleReusePlayModeTests : PlayModeWorldFixture
    {
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const uint BreakSeed = 713;
        private const float Scale = 1.65f;
        private const float KinematicsToleranceSqr = 0.05f * 0.05f;

        private static readonly Vector3 ReusedVelocity = new(40f, -25f, 0f);
        private static readonly Vector3 ReusedSpin = new(0f, 0f, 25f);

        private GameObject holder;

        public override void TearDown()
        {
            DestroyTestObject(holder);
            foreach (var vfx in Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None))
                DestroyTestObject(vfx);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Break_ReuseFragmentDuringSpawn_NewKinematicsSurviveSettle()
        {
            var spawner = NewSpawner(out var settings, out var fragSettings);
            var paints = ReadPaints(settings.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>());
            var parent = spawner.Spawn(new Pose(Vector3.zero, Quaternion.identity),
                Attributes(settings, Vector3.zero, Vector3.zero), BreakSeed);

            AsteroidController reused = null;
            spawner.OnFragmentSpawned += rock =>
            {
                if (reused)
                    return;
                spawner.Despawn(rock);
                var again = spawner.Spawn(new Pose(new Vector3(400f, 0f, 0f), Quaternion.identity),
                    Attributes(settings, ReusedVelocity, ReusedSpin), BreakSeed);
                Assert.That(again, Is.SameAs(rock),
                    "OnFragmentSpawned runs inside the spawn loop, so the pool must hand that component back");
                again.Rb.angularDamping = 0f;
                reused = again;
            };

            Break(parent);
            Assert.That(reused, Is.Not.Null, "lethal damage must spawn a fragment");
            Assert.That(reused, Is.Not.SameAs(parent));
            AssertKinematics(reused, "the new spawn's kinematics are intact when the fragment loop returns");

            var paint = paints[reused.MeshIndex];
            var materialAfterSpawn = reused.Renderer.sharedMaterial;
            yield return WaitUntilInactive(parent.gameObject, FramesUntilSettle(fragSettings.maxFragments));

            Assert.That(parent.gameObject.activeSelf, Is.False,
                "the broken parent must despawn when its fragment settle finishes");
            Assert.That(reused.gameObject.activeSelf, Is.True,
                "the rock that reused the fragment component must stay spawned");
            AssertKinematics(reused, "deferred settle must not rewrite a component reused during OnFragmentSpawned");
            Assert.That(materialAfterSpawn, Is.SameAs(paint),
                "shared material after the spawn loop");
            Assert.That(reused.Renderer.sharedMaterial, Is.SameAs(paint),
                "shared material after the parent settle");
        }

        [UnityTest]
        public IEnumerator Break_DespawnAllMidSettle_RefillSurvives_LaterSpawnsStayUnique()
        {
            var spawner = NewSpawner(out var settings, out var fragSettings);
            var parent = spawner.Spawn(new Pose(Vector3.zero, Quaternion.identity),
                Attributes(settings, Vector3.zero, Vector3.zero), BreakSeed);
            Break(parent);

            var population = spawner.ActiveCount;
            Assert.That(population, Is.GreaterThan(1),
                "the break must leave the parent and its fragments live until settle");
            spawner.DespawnAll();
            Assert.That(spawner.ActiveCount, Is.EqualTo(0));

            var refilled = new AsteroidController[population];
            for (var i = 0; i < population; i++)
                refilled[i] = SpawnAt(spawner, settings, 40f * (i + 1));
            Assert.That(spawner.ActiveCount, Is.EqualTo(population),
                "refill must take a live rock for every despawned one");
            Assert.That(Distinct(refilled), Is.EqualTo(population), "refill instances must already be unique");

            yield return WaitFrames(FramesUntilSettle(fragSettings.maxFragments));

            var alive = new bool[population];
            for (var i = 0; i < population; i++)
                alive[i] = refilled[i].gameObject.activeSelf;
            var countAfterWindow = spawner.ActiveCount;

            var next = new AsteroidController[population];
            for (var i = 0; i < population; i++)
                next[i] = SpawnAt(spawner, settings, 40f * (population + i + 1));

            Assert.That(countAfterWindow, Is.EqualTo(population),
                "the old settle must not despawn rocks spawned after DespawnAll");
            for (var i = 0; i < population; i++)
                Assert.That(alive[i], Is.True, "a refill rock was despawned when the old break settled");
            Assert.That(spawner.ActiveCount, Is.EqualTo(population * 2));
            Assert.That(Distinct(refilled, next), Is.EqualTo(population * 2),
                "a later spawn reused an instance the old settle had already handed out");
        }

        // Covers each fragment yield, the finishing step, and resume-order slack.
        private static int FramesUntilSettle(int maxFragments) => maxFragments + 8;

        private AsteroidSpawner NewSpawner(out AsteroidSpawnSettings settings, out AsteroidFragSettings fragSettings)
        {
            settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            fragSettings = AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath);
            holder = new GameObject("Asteroid spawner");
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings", fragSettings);
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));
            return spawner;
        }

        private static AsteroidController SpawnAt(AsteroidSpawner spawner, AsteroidSpawnSettings settings, float x) =>
            spawner.Spawn(new Pose(new Vector3(x, 0f, 0f), Quaternion.identity),
                Attributes(settings, Vector3.zero, Vector3.zero), BreakSeed);

        private static int Distinct(params AsteroidController[][] groups)
        {
            var seen = new HashSet<int>();
            foreach (var group in groups)
            {
                foreach (var rock in group)
                    seen.Add(rock.GetInstanceID());
            }
            return seen.Count;
        }

        private static AsteroidAttributes Attributes(AsteroidSpawnSettings settings, Vector3 velocity, Vector3 spin)
        {
            var info = settings.meshInfos[0];
            return new AsteroidAttributes(info, 0, info.cachedVolume * Scale * Scale * Scale * settings.density,
                Scale, velocity, spin);
        }

        private static void Break(AsteroidController rock) =>
            rock.Damage.TakeDamage(new DamageInfo(rock.Damage.MaxHealth + 1, DamageKind.Collision,
                ShipId.Invalid, 2f, new Vector3(4f, 1f, 0f), rock.transform.position));

        private static void AssertKinematics(AsteroidController rock, string message)
        {
            Assert.That((rock.Rb.linearVelocity - ReusedVelocity).sqrMagnitude, Is.LessThan(KinematicsToleranceSqr),
                message + " (linear)");
            Assert.That((rock.Rb.angularVelocity - ReusedSpin).sqrMagnitude, Is.LessThan(KinematicsToleranceSqr),
                message + " (angular)");
        }

        private static IEnumerator WaitUntilInactive(GameObject obj, int frames)
        {
            for (var i = 0; i < frames && obj.activeSelf; i++)
                yield return null;
        }

        private static IEnumerator WaitFrames(int frames)
        {
            for (var i = 0; i < frames; i++)
                yield return null;
        }

        private static Material[] ReadPaints(DrawnAsteroidAppearance appearance)
        {
            var shapes = new SerializedObject(appearance).FindProperty("shapes");
            var paints = new Material[shapes.arraySize];
            for (var i = 0; i < paints.Length; i++)
                paints[i] = (Material)shapes.GetArrayElementAtIndex(i).FindPropertyRelative("paint").objectReferenceValue;
            return paints;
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
