#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fields;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class FixedCoverSpawnPlayModeTests : PlayModeWorldFixture
    {
        private const string FieldPrefabPath = "Assets/Prefabs/Asteroid/AsteroidController.prefab";

        private readonly List<Object> created = new();
        private SimulationMode savedMode;

        public override void SetUp()
        {
            base.SetUp();
            savedMode = Physics.simulationMode;
            // Rocks hold their spawn pose, so overlap is measured before any depenetration.
            Physics.simulationMode = SimulationMode.Script;
        }

        public override void TearDown()
        {
            Physics.simulationMode = savedMode;
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator RegisteredFixedCover_MustNotContainBaselineSpawn()
        {
            var probe = SpawnField(null);
            yield return null;
            var candidate = probe.GetComponentsInChildren<AsteroidController>()
                .OrderBy(rock => GamePlane.WorldPointToPlane(rock.transform.position).sqrMagnitude).First();
            var candidatePos = candidate.transform.position;
            Object.DestroyImmediate(probe.transform.parent.gameObject);

            var cover = MakeBoxCover(candidatePos + Vector3.right * 3f, new Vector3(8f, 12f, 30f));
            var field = SpawnField(cover);
            Assert.That(field.AnyObstacleWithin(GamePlane.WorldPointToPlane(candidatePos), 0.1f), Is.True,
                "test premise: the field sees the cover over the candidate");
            yield return null;

            var overlaps = Overlaps(field, new[] { cover }, out _);
            TestContext.WriteLine($"candidate={GamePlane.WorldPointToPlane(candidatePos)} " +
                                  $"rocks={field.GetComponentsInChildren<AsteroidController>().Length} overlaps={overlaps.Count}");
            Assert.That(overlaps.Select(o => $"{o.Rock.name} depth={o.Depth:F3}"), Is.Empty,
                "A baseline rock spawned inside registered solid fixed cover.");
        }

        [UnityTest, Category("RequiresLfsPng")]
        [TestCase("shoal", ExpectedResult = null)]
        [TestCase("veil", ExpectedResult = null)]
        public IEnumerator AuthoredFixedCover_HoldsNoBaselineRock(string faction)
        {
            var holder = Track(new GameObject($"{faction} sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(TestAssets.RunSector(faction), holder.transform);
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            Substrate.Services.ShipServices.Compose(units, units.transform, false);
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(sector.StartPoint);
            Track(hero.gameObject);
            sector.Initialize(units, Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false,
                default, hero, SectorRun.Stage(sector, 0, sector.Locales[0]));
            yield return sector.Setup();
            holder.SetActive(true);
            yield return Settle();

            var field = (UpdatingAsteroidField)sector.ObstacleField;
            var covers = sector.GetComponentsInChildren<FixedCover>();
            Assert.That(covers, Is.Not.Empty, "test premise: the sector registers fixed cover");
            var found = new List<string>();
            var worstReach = 0f;

            void Measure(string pass)
            {
                var overlaps = Overlaps(field, covers, out var reachRatio);
                worstReach = Mathf.Max(worstReach, reachRatio);
                foreach (var o in overlaps)
                    found.Add($"{pass}: {o.Rock.name} in {o.Cover.name} depth={o.Depth:F3} shell={o.InsideShell} " +
                              $"at {GamePlane.WorldPointToPlane(o.Rock.transform.position)} r={o.Rock.Radius:F2} reach={o.Reach:F2}");
                TestContext.WriteLine($"{pass}: live={field.GetComponentsInChildren<AsteroidController>().Length} " +
                                      $"overlaps={overlaps.Count} reachRatio={reachRatio:F2}");
            }

            Measure("initial");
            for (var lap = 1; lap <= 2; lap++)
            {
                foreach (var cover in covers)
                {
                    var bounds = Bounds(cover);
                    hero.transform.position = GamePlane.ProjectOntoPlane(bounds.center);
                    yield return Settle();
                    var near = field.GetComponentsInChildren<AsteroidController>()
                        .Count(rock => Expand(bounds, 10f).Contains(GamePlane.ProjectOntoPlane(rock.transform.position)));
                    TestContext.Write($"lap{lap} {cover.name} extent={bounds.size} nearRocks={near} | ");
                    Measure($"lap{lap} {cover.name}");
                }
                hero.transform.position = GamePlane.PlanePointToWorld(sector.StartPoint + new Vector2(2000f, 2000f));
                yield return Settle();
            }

            TestContext.WriteLine($"worst plane hull reach / volume radius = {worstReach:F2}");
            foreach (var line in found) TestContext.WriteLine(line);
            Assert.That(found, Is.Empty, $"{faction}: a baseline rock spawned inside authored fixed cover.");
        }

        private readonly struct Overlap
        {
            public readonly AsteroidController Rock;
            public readonly FixedCover Cover;
            public readonly float Depth;
            public readonly bool InsideShell;
            public readonly float Reach;

            public Overlap(AsteroidController rock, FixedCover cover, float depth, bool insideShell, float reach)
            {
                Rock = rock;
                Cover = cover;
                Depth = depth;
                InsideShell = insideShell;
                Reach = reach;
            }
        }

        // Every live rock whose real convex hull penetrates, or sits wholly inside, a solid cover collider.
        private static List<Overlap> Overlaps(UpdatingAsteroidField field, IReadOnlyList<FixedCover> covers, out float worstReachRatio)
        {
            var result = new List<Overlap>();
            worstReachRatio = 0f;
            var rocks = field.GetComponentsInChildren<AsteroidController>();
            var hulls = rocks.Select(rock => rock.GetComponentInChildren<MeshCollider>(true)).ToArray();
            var was = hulls.Select(h => h.enabled).ToArray();
            foreach (var hull in hulls) hull.enabled = true;
            Physics.SyncTransforms();
            for (var i = 0; i < rocks.Length; i++)
            {
                var rock = rocks[i];
                var hull = hulls[i];
                var reach = PlaneReach(hull);
                var expected = rock.AsteroidSpawner.Settings.meshInfos[rock.MeshIndex].colliderMesh;
                Assert.That(hull.sharedMesh, Is.SameAs(expected), "The streamed collider must match the rock's current shape.");
                worstReachRatio = Mathf.Max(worstReachRatio, reach / rock.Radius);
                foreach (var cover in covers)
                foreach (var solid in cover.SolidColliders)
                {
                    if (!solid.enabled || !solid.gameObject.activeInHierarchy || !solid.bounds.Intersects(hull.bounds)) continue;
                    var depth = Physics.ComputePenetration(hull, hull.transform.position, hull.transform.rotation,
                        solid, solid.transform.position, solid.transform.rotation, out _, out var d) ? d : 0f;
                    var shell = InsideShell(solid, rock.transform.position);
                    if (depth > 0f || shell) result.Add(new Overlap(rock, cover, depth, shell, reach));
                }
            }
            for (var i = 0; i < hulls.Length; i++) hulls[i].enabled = was[i];
            return result;
        }

        private static bool InsideShell(Collider solid, Vector3 center)
        {
            var mesh = solid as MeshCollider;
            if (!mesh || mesh.convex || !mesh.bounds.Contains(center)) return false;
            var normal = GamePlane.Normal;
            var depth = mesh.bounds.extents.magnitude * 2f + 1f;
            return mesh.Raycast(new Ray(center + normal * depth, -normal), out _, depth * 2f) &&
                   mesh.Raycast(new Ray(center - normal * depth, normal), out _, depth * 2f);
        }

        private static float PlaneReach(MeshCollider hull)
        {
            var t = hull.transform;
            var center = GamePlane.WorldPointToPlane(t.position);
            var max = 0f;
            foreach (var v in hull.sharedMesh.vertices)
                max = Mathf.Max(max, (GamePlane.WorldPointToPlane(t.TransformPoint(v)) - center).magnitude);
            return max;
        }

        private static Bounds Bounds(FixedCover cover)
        {
            var solids = cover.SolidColliders.Where(c => c.enabled && c.gameObject.activeInHierarchy).ToArray();
            var b = solids[0].bounds;
            foreach (var c in solids) b.Encapsulate(c.bounds);
            return b;
        }

        private static Bounds Expand(Bounds b, float pad)
        {
            b.Expand(new Vector3(pad * 2f, pad * 2f, 1000f));
            return b;
        }

        // Frames until the streamed set stops changing.
        private static IEnumerator Settle()
        {
            var last = -1;
            var stable = 0;
            for (var frame = 0; frame < 600 && stable < 5; frame++)
            {
                yield return null;
                var count = Object.FindObjectsByType<AsteroidController>(FindObjectsSortMode.None).Length;
                stable = count == last ? stable + 1 : 0;
                last = count;
            }
        }

        private UpdatingAsteroidField SpawnField(FixedCover cover)
        {
            var holder = Track(new GameObject("Field holder"));
            holder.SetActive(false);
            var field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath), holder.transform)
                .GetComponent<UpdatingAsteroidField>();
            if (cover) field.SetFixedCover(new[] { cover });
            holder.SetActive(true);
            return field;
        }

        private FixedCover MakeBoxCover(Vector3 center, Vector3 size)
        {
            var host = Track(new GameObject("Box cover") { layer = LayerIds.Asteroid });
            host.SetActive(false);
            host.transform.position = center;
            host.AddComponent<Rigidbody>().isKinematic = true;
            host.AddComponent<BoxCollider>().size = size;
            var cover = host.AddComponent<FixedCover>();
            host.SetActive(true);
            Physics.SyncTransforms();
            return cover;
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }
    }
}
#endif
