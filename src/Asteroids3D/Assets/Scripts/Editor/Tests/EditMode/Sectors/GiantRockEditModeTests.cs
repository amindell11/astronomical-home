using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Asteroids.Visual;
using Damage;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Terrain;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>The giant rock's slice cover holds each rock collider's whole slice with no opening and hugs a sphere; the shipped look and rock set line up shape for shape; the field reports fixed circles beside its rocks before it starts; a produced giant hands the field its circles and a moat no baseline rock spawns in; and its placement keeps the moat off the start-to-centre line.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class GiantRockEditModeTests
    {
        private const string DrawnRockPath = "Assets/Visuals/Vfx/LayeredExplosion/Prefabs/FragmentingDrawnAsteroid.prefab";
        private const string RockSetPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const int Bins = 32;

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        [Test]
        public void Cover_HoldsEveryPointOfEachRockColliderSlice_WithNoOpeningBetweenRimCircles()
        {
            var rockSet = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(RockSetPath);
            for (var shape = 0; shape < rockSet.meshInfos.Length; shape++)
            {
                var mesh = rockSet.meshInfos[shape].colliderMesh;
                var slice = SliceCover.Slice(mesh.vertices, mesh.triangles, Quaternion.AngleAxis(37f * shape, GamePlane.Normal));
                var circles = SliceCover.Cover(slice, Bins);

                for (var i = 0; i < slice.Count; i += 2)
                    for (var k = 0; k <= 8; k++)
                    {
                        var point = Vector2.Lerp(slice[i], slice[i + 1], k / 8f);
                        Assert.IsTrue(Inside(circles, point), $"Shape {shape}: slice point {point} lies outside every circle.");
                    }
            }
        }

        [Test]
        public void ShippedLookAndRockSet_LineUpShapeForShape()
        {
            var giant = Track(new GameObject("Giant")).AddComponent<GiantRock>();
            Wire(giant, Track(new GameObject("Field")).AddComponent<UpdatingAsteroidField>());
            Assert.DoesNotThrow(() => giant.CheckRow(new SectorEntry { giantRock = true }));
        }

        [Test]
        public void RollShape_NeverYieldsAnExcludedShape_AndReachesEveryOther()
        {
            Random.InitState(4);
            var seen = new HashSet<int>();
            for (var i = 0; i < 500; i++)
                seen.Add(GiantRock.RollShape(10, new[] { 4 }));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 5, 6, 7, 8, 9 }, seen);
        }

        [Test]
        public void Cover_OfASphere_IsNearlyItsCircle()
        {
            var sphere = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            var mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            var circles = SliceCover.Cover(SliceCover.Slice(mesh.vertices, mesh.triangles, Quaternion.identity), Bins);
            const float radius = 0.5f;

            Assert.AreEqual(1 + Bins, circles.Length);
            Assert.Less(circles[0].center.magnitude, 0.06f * radius, "The core sits near the sphere's centre.");
            Assert.Greater(circles[0].radius, 0.97f * radius, "The core fills nearly the whole slice.");
            var bulge = 0.42f * radius * Mathf.Sin(Mathf.PI / Bins) + 1e-3f;
            foreach (var circle in circles)
                Assert.LessOrEqual(circle.center.magnitude + circle.radius, radius + bulge,
                    "No rim circle bulges past the bound.");
        }

        [Test]
        public void Field_ReportsFixedCirclesBesideItsRocks_BeforeItStarts()
        {
            var field = Track(new GameObject("Field")).AddComponent<UpdatingAsteroidField>();
            var near = new DetectedObstacle(GamePlane.PlanePointToWorld(new Vector2(10f, 0f)), 4f, null);
            var far = new DetectedObstacle(GamePlane.PlanePointToWorld(new Vector2(200f, 0f)), 4f, null);
            field.SetFixedObstacles(new[] { near, far });

            var buffer = new DetectedObstacle[8];
            Assert.AreEqual(1, field.QueryObstacles(Vector2.zero, 7f, buffer), "Only the circle reaching into the box is reported.");
            Assert.AreEqual(near.position, buffer[0].position);
            Assert.AreEqual(4f, buffer[0].radius);
            Assert.IsTrue(field.AnyObstacleWithin(Vector2.zero, 6.5f));
            Assert.IsFalse(field.AnyObstacleWithin(Vector2.zero, 5.5f));
        }

        [Test]
        public void ProducedGiant_HandsTheFieldItsCircles_AndAMoatNoBaselineRockSpawnsIn()
        {
            Random.InitState(1864);
            var sector = Track(new GameObject("Sector")).AddComponent<Sector>();
            var fieldObject = Track(new GameObject("Field"));
            var field = fieldObject.AddComponent<UpdatingAsteroidField>();
            var spawner = fieldObject.AddComponent<AsteroidFieldSpawner>();
            var giant = Track(new GameObject("Giant")).AddComponent<GiantRock>();
            Wire(giant, field);
            using (var serialized = new SerializedObject(spawner))
            {
                serialized.FindProperty("field").objectReferenceValue = field;
                serialized.FindProperty("giantRock").objectReferenceValue = giant;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var ctx = new SectorBuildContext(null, null, false, sector, default,
                row: new SectorEntry { giantRock = true, field = Track(ScriptableObject.CreateInstance<AsteroidFieldSettings>()) });
            Drive(giant.Build(ctx));
            Drive(spawner.Build(ctx));

            Assert.Greater(giant.Obstacles.Count, Bins / 2, "The giant is covered by many circles.");
            var hull = (MeshCollider)giant.Obstacles[0].collider;
            Assert.AreEqual(LayerIds.Asteroid, hull.gameObject.layer, "Physics sight sees the giant as a rock.");
            Assert.IsTrue(hull.convex, "The giant collides through a convex rock collider, like any rock.");
            CollectionAssert.Contains(
                System.Array.ConvertAll(AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(RockSetPath).meshInfos,
                    info => info.colliderMesh), hull.sharedMesh, "It wears a field rock's own collider mesh.");
            Assert.IsFalse(hull.attachedRigidbody, "The giant is static.");
            Assert.IsFalse(DamageableColliders.TryGet(hull, out _), "The giant takes no damage.");
            var moat = giant.Moat.Value;
            var buffer = new DetectedObstacle[64];
            Assert.AreEqual(giant.Obstacles.Count, field.QueryObstacles(moat.Center, moat.Radius, buffer),
                "The field reports every one of the giant's circles.");

            var clearings = spawner.Clearings();
            CollectionAssert.Contains(clearings, moat, "The field's clearings carry the moat.");
            var layout = new AsteroidFieldLayout(4242, LayoutParams(clearings));
            var specs = new List<FieldAsteroidSpec>();
            for (var cx = -3; cx <= 3; cx++)
                for (var cy = -3; cy <= 3; cy++)
                    layout.GenerateCell(cx, cy, specs);
            Assert.Greater(specs.Count, 0, "test premise: the patch holds rocks");
            foreach (var spec in specs)
                Assert.Greater(Vector2.Distance(spec.PlanePosition, moat.Center), moat.Radius,
                    $"{spec.Id} spawned inside the giant's moat.");
        }

        [Test]
        public void Place_SitsAlongTheRoute_AndKeepsTheMoatOffItByTheMargin()
        {
            var start = new Vector2(-20f, 10f);
            var centre = new Vector2(80f, 10f);
            const float moatReach = 24f;
            const float margin = 6f;
            for (var seed = 0; seed < 64; seed++)
            {
                Random.InitState(seed);
                var point = GiantRock.Place(start, centre, moatReach, new Vector2(0.3f, 0.7f), new Vector2(20f, 48f), margin);
                var along = (point.x - start.x) / (centre.x - start.x);
                Assert.That(along, Is.InRange(0.3f, 0.7f), "Along the route within the rolled fraction.");
                Assert.That(Mathf.Abs(point.y - start.y), Is.InRange(moatReach + margin, 48f),
                    "Off the route by the rolled offset, never inside the margin.");
            }
        }

        [Test]
        public void Place_WithTheStartOnTheCentre_SitsTheOffsetFromTheStart()
        {
            var start = new Vector2(5f, -5f);
            for (var seed = 0; seed < 64; seed++)
            {
                Random.InitState(seed);
                var point = GiantRock.Place(start, start, 24f, new Vector2(0.3f, 0.7f), new Vector2(38f, 48f), 6f);
                Assert.That(Vector2.Distance(point, start), Is.InRange(38f, 48f));
            }
        }

        private static void Wire(GiantRock giant, UpdatingAsteroidField field)
        {
            using var serialized = new SerializedObject(giant);
            serialized.FindProperty("look").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(DrawnRockPath).GetComponent<DrawnAsteroidAppearance>();
            serialized.FindProperty("field").objectReferenceValue = field;
            serialized.FindProperty("rockSet").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(RockSetPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool Inside(DetectedObstacle.PlaneCircle[] circles, Vector2 point)
        {
            foreach (var circle in circles)
                if ((point - circle.center).magnitude <= circle.radius + 1e-4f) return true;
            return false;
        }

        private static FieldGenerationParams LayoutParams(ExclusionVolume[] clearings) => new()
        {
            CellSize = 40f,
            AverageAsteroidsPerCell = 6f,
            NoiseFrequency = 0.35f,
            DensityMultiplierRange = new Vector2(0.3f, 1.7f),
            FieldRadius = 400f,
            MeshVolumes = new[] { 1f, 3f, 8f },
            MeshDensity = 2f,
            MassScaleRange = new Vector2(0.5f, 2f),
            VelocityRange = new Vector2(0.5f, 2f),
            SpinRange = new Vector2(-30f, 30f),
            ExclusionVolumes = clearings
        };

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }
    }
}
