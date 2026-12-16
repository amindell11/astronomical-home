#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

namespace Tests.PlayMode.Presentation
{
    [Category("Asteroids")]
    public sealed class DrawnAsteroidAppearancePlayModeTests : PlayModeWorldFixture
    {
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string FragSettingsPath = "Assets/Settings/Asteroids/FragSettings.asset";
        private const string ExplosionName = "LayeredAsteroidExplosion";
        private const uint BreakSeed = 713;

        private GameObject holder;
        private GameObject template;
        private PooledVFX explosion;
        private readonly List<Object> assets = new();

        public override void TearDown()
        {
            DestroyTestObject(holder);
            DestroyTestObject(template);
            DestroyTestObject(explosion);
            foreach (var asset in assets)
                if (asset) Object.DestroyImmediate(asset);
            assets.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ABrokenRock_HidesItsLayers_ItsFragmentsWearTheirShape_AndReuseRestoresThem()
        {
            var settings = SettingsWithAnOutlineOnTheFirstShape();
            var shapes = ReadShapes(settings.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>());
            Assert.That(shapes[0].contour, Is.Not.SameAs(shapes[0].surface), "test premise: one shape has its own outline");

            var spawner = NewSpawner(settings);
            var fragments = new List<(int shape, (Mesh, Mesh, Material, Mesh) worn)>();
            spawner.OnFragmentSpawned += rock => fragments.Add((rock.MeshIndex, Worn(rock)));
            holder.SetActive(true);
            spawner.SetCollisionDamageLaw(new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 1f));

            var parent = spawner.Spawn(new Pose(Vector3.zero, Quaternion.identity), Attributes(settings, shape: 0), BreakSeed);
            Assert.That(Worn(parent), Is.EqualTo(shapes[0]));
            var priorExplosions = ActiveExplosions().ToList();

            parent.Damage.TakeDamage(new DamageInfo(parent.Damage.MaxHealth + 1, DamageKind.Collision,
                ShipId.Invalid, 2, new Vector3(4, 1, 0), parent.transform.position));

            Assert.That(Layer(parent, "Crease drawing").gameObject.activeSelf, Is.False);
            Assert.That(Layer(parent, "Outer contour").gameObject.activeSelf, Is.False);
            explosion = ActiveExplosions().Except(priorExplosions).Single();
            Assert.That(fragments, Is.Not.Empty, "Lethal damage must fragment the asteroid.");
            foreach (var (shape, worn) in fragments)
                Assert.That(worn, Is.EqualTo(shapes[shape]), "A fragment wears its own shape's layers.");

            for (var frame = 0; frame < 300 && parent.gameObject.activeSelf; frame++)
                yield return null;
            Assert.That(parent.gameObject.activeSelf, Is.False, "The destroyed asteroid must return to the pool.");

            var reused = spawner.Spawn(new Pose(Vector3.zero, Quaternion.identity), Attributes(settings, shape: 1), BreakSeed);
            Assert.That(reused, Is.SameAs(parent));
            Assert.That(Worn(reused), Is.EqualTo(shapes[1]), "A reused rock changes every layer with its shape.");
            Assert.That(Layer(reused, "Crease drawing").gameObject.activeSelf, Is.True);
            Assert.That(Layer(reused, "Outer contour").gameObject.activeSelf, Is.True);
        }

        private AsteroidSpawnSettings SettingsWithAnOutlineOnTheFirstShape()
        {
            var stock = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            template = new GameObject("Template holder");
            template.SetActive(false);
            var rock = Object.Instantiate(stock.asteroidPrefab, template.transform);
            using (var appearance = new SerializedObject(rock.GetComponent<DrawnAsteroidAppearance>()))
            {
                appearance.FindProperty("shapes").GetArrayElementAtIndex(0).FindPropertyRelative("contour")
                    .objectReferenceValue = Track(new Mesh { name = "Smoothed contour" });
                appearance.ApplyModifiedPropertiesWithoutUndo();
            }
            var settings = Track(Object.Instantiate(stock));
            settings.asteroidPrefab = rock;
            return settings;
        }

        private static AsteroidAttributes Attributes(AsteroidSpawnSettings settings, int shape)
        {
            const float scale = 1.65f;
            var info = settings.meshInfos[shape];
            return new AsteroidAttributes(info, shape, info.cachedVolume * scale * scale * scale * settings.density,
                scale, Vector3.zero, Vector3.zero);
        }

        private AsteroidSpawner NewSpawner(AsteroidSpawnSettings settings)
        {
            holder = new GameObject("Asteroid spawner");
            holder.SetActive(false);
            SetReference(holder.AddComponent<Fragger>(), "asteroidFragAsteroidFragSettings",
                AssetDatabase.LoadAssetAtPath<AsteroidFragSettings>(FragSettingsPath));
            var spawner = holder.AddComponent<AsteroidSpawner>();
            SetReference(spawner, "settings", settings);
            return spawner;
        }

        private T Track<T>(T asset) where T : Object
        {
            assets.Add(asset);
            return asset;
        }

        private static (Mesh surface, Mesh drawing, Material paint, Mesh contour) Worn(AsteroidController rock) =>
            (rock.CurrentMesh, Layer(rock, "Crease drawing").GetComponent<MeshFilter>().sharedMesh,
                rock.Renderer.sharedMaterial, Layer(rock, "Outer contour").GetComponent<MeshFilter>().sharedMesh);

        private static (Mesh surface, Mesh drawing, Material paint, Mesh contour)[] ReadShapes(DrawnAsteroidAppearance appearance)
        {
            var shapes = new SerializedObject(appearance).FindProperty("shapes");
            return Enumerable.Range(0, shapes.arraySize).Select(shapes.GetArrayElementAtIndex).Select(shape =>
            {
                var surface = Read<Mesh>(shape, "surface");
                var outline = Read<Mesh>(shape, "contour");
                return (surface, Read<Mesh>(shape, "drawing"), Read<Material>(shape, "paint"), outline ? outline : surface);
            }).ToArray();
        }

        private static T Read<T>(SerializedProperty shape, string field) where T : Object =>
            (T)shape.FindPropertyRelative(field).objectReferenceValue;

        private static IEnumerable<PooledVFX> ActiveExplosions() =>
            Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None)
                .Where(v => v.name.StartsWith(ExplosionName) && v.gameObject.activeInHierarchy);

        private static Transform Layer(AsteroidController rock, string name) => rock.transform.Find(name);

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
