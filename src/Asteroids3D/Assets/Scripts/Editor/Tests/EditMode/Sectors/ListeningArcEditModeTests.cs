using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Terrain;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class ListeningArcEditModeTests
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const string VeilPath = "Assets/Settings/Factions/Veil.asset";
        private const string TrialSectorPath = "Assets/Prefabs/Sectors/TrialSector.prefab";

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
        public void ShippedTrialSector_PlacesTheArcInWhicheverSectorTheRunDealsVeil()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            var veil = AssetDatabase.LoadAssetAtPath<Faction>(VeilPath);
            var arc = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSectorPath).GetComponentInChildren<ListeningArc>(true);
            Assert.IsNotNull(arc, "The trial sector carries a Listening Arc element.");
            Assert.DoesNotThrow(() => arc.CheckRow(run.Sectors[0]));

            for (var i = 0; i < run.Sectors.Count; i++)
                Assert.AreEqual(run.Sectors[i].faction == veil, arc.Places(run.Sectors[i]),
                    $"Undealt row {i}, as the preview loads it.");

            var landed = new HashSet<int>();
            for (var seed = 0; seed < 64; seed++)
            {
                var dealt = run.DealFactions(new System.Random(seed));
                for (var i = 0; i < dealt.Length; i++)
                    Assert.AreEqual(dealt[i] == veil, arc.Places(run.Sectors[i].WithFaction(dealt[i])),
                        $"Seed {seed}, sector {i}: the arc goes where Veil is dealt and nowhere else.");
                landed.Add(System.Array.IndexOf(dealt, veil));
            }
            Assert.Greater(landed.Count, 1, "test premise: the deal moves Veil between sectors");
        }

        [Test]
        public void ShippedTrialSector_BuildsTheArc_AndItsFieldForwardsIt()
        {
            var sector = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSectorPath);
            var arc = sector.GetComponentInChildren<ListeningArc>(true);
            CollectionAssert.Contains(sector.GetComponent<Sector>().Spawners, arc, "The sector's manifest builds the arc.");
            var spawner = sector.GetComponentInChildren<AsteroidFieldSpawner>(true);
            using var serialized = new SerializedObject(spawner);
            Assert.AreEqual(arc, serialized.FindProperty("listeningArc").objectReferenceValue);
        }

        [Test]
        public void CheckRow_Throws_WhenTheElementLacksItsPiece()
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var arc = Track(new GameObject("Arc")).AddComponent<ListeningArc>();
            Wire(arc, faction, null, Track(new GameObject("Field")).AddComponent<UpdatingAsteroidField>());
            Assert.Throws<System.InvalidOperationException>(() => arc.CheckRow(new SectorEntry { faction = faction }));
        }

        [Test]
        public void Place_PutsTheGapOnTheRoute_AndTurnsThePieceAlongIt()
        {
            var (gap, heading) = ListeningArc.Place(new Vector2(-20f, 10f), new Vector2(80f, 10f), 0.35f, 45f);
            Assert.That(Vector2.Distance(gap, new Vector2(15f, 10f)), Is.LessThan(1e-4f));
            Assert.That(Vector2.Distance(heading, Vector2.right), Is.LessThan(1e-4f));

            var turn = ListeningArc.Turn(heading);
            Assert.That(Vector3.Distance(turn * Vector3.up, GamePlane.PlaneDirToWorld(Vector2.right)), Is.LessThan(1e-4f),
                "The piece's +Y runs along the route.");
            Assert.That(Mathf.Abs(Vector3.Dot(turn * Vector3.forward, GamePlane.Normal)), Is.GreaterThan(0.9999f),
                "The piece stays flat on the plane.");
        }

        [Test]
        public void Cover_RefusesACollider_ItCannotSlice()
        {
            var box = Track(GameObject.CreatePrimitive(PrimitiveType.Cube)).GetComponent<BoxCollider>();
            Assert.Throws<System.InvalidOperationException>(() =>
                ListeningArc.Cover(box, 16, new List<DetectedObstacle>()));
        }

        [Test]
        public void InactiveSectorSetup_HandsTheFieldEachPlaneCrossingSolid_OnlyForVeil()
        {
            var veil = Track(ScriptableObject.CreateInstance<Faction>());
            var other = Track(ScriptableObject.CreateInstance<Faction>());
            var sector = Track(new GameObject("Sector")).AddComponent<Sector>();
            var fieldObject = Track(new GameObject("Field"));
            var field = fieldObject.AddComponent<UpdatingAsteroidField>();
            var spawner = fieldObject.AddComponent<AsteroidFieldSpawner>();
            var arc = Track(new GameObject("Arc")).AddComponent<ListeningArc>();
            sector.transform.position = GamePlane.PlanePointToWorld(new Vector2(55f, 24f));
            arc.transform.SetParent(sector.transform, false);
            sector.gameObject.SetActive(false);
            Wire(arc, veil, Piece(), field);
            using (var serialized = new SerializedObject(spawner))
            {
                serialized.FindProperty("field").objectReferenceValue = field;
                serialized.FindProperty("listeningArc").objectReferenceValue = arc;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var settings = Track(ScriptableObject.CreateInstance<AsteroidFieldSettings>());

            Drive(arc.Build(Context(sector, new SectorEntry { faction = other, field = settings })));
            Assert.AreEqual(0, arc.transform.childCount, "Another faction's sector has no arc.");
            Assert.IsEmpty(arc.Obstacles);

            var ctx = Context(sector, new SectorEntry { faction = veil, field = settings });
            Drive(arc.Build(ctx));
            Drive(spawner.Build(ctx));

            var placed = arc.transform.GetChild(0);
            Assert.IsFalse(placed.gameObject.activeInHierarchy);
            var (gap, _) = ListeningArc.Place(sector.StartPoint, GamePlane.WorldPointToPlane(sector.transform.position), 0.35f, 45f);
            Assert.That(Vector2.Distance(GamePlane.WorldPointToPlane(placed.position), gap), Is.LessThan(1e-3f));
            Assert.AreEqual(3, arc.Clearings.Count, "The gap's clearing, then one per solid that crosses the plane; the floating one has none.");
            Assert.That(Vector2.Distance(arc.Clearings[0].Center, gap), Is.LessThan(1e-3f), "The first clearing keeps the gap's lane open.");
            Assert.AreEqual(14f, arc.Clearings[0].Radius);
            var relay = placed.Find("Relay");
            var relayCentre = GamePlane.WorldPointToPlane(relay.position);
            Assert.That(arc.Clearings, Has.Some.Matches<ExclusionVolume>(clearing =>
                Vector2.Distance(clearing.Center, relayCentre) < 1e-3f && Mathf.Abs(clearing.Radius - 11f) < 1e-3f));
            Assert.That(arc.Obstacles, Has.Some.Matches<DetectedObstacle>(obstacle =>
                obstacle.collider.transform == relay));
            foreach (var obstacle in arc.Obstacles)
            {
                Assert.AreNotEqual("Floating", obstacle.collider.name);
                Assert.IsTrue(obstacle.collider.transform.IsChildOf(placed));
                Assert.IsTrue(obstacle.collider.GetComponent<GiantRockContact>(), "Each solid prices a strike as a rock.");
            }

            var buffer = new DetectedObstacle[128];
            Assert.AreEqual(arc.Obstacles.Count,
                field.QueryObstacles(GamePlane.WorldPointToPlane(placed.position), 200f, buffer),
                "The field reports every one of the arc's circles.");
            var clearings = spawner.Clearings();
            foreach (var clearing in arc.Clearings)
                CollectionAssert.Contains(clearings, clearing, "The field's clearings carry the arc's.");
        }

        private GameObject Piece()
        {
            var piece = Track(new GameObject("Piece"));
            var shoulder = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            shoulder.name = "Shoulder";
            Object.DestroyImmediate(shoulder.GetComponent<BoxCollider>());
            var hull = shoulder.AddComponent<MeshCollider>();
            hull.sharedMesh = shoulder.GetComponent<MeshFilter>().sharedMesh;
            hull.convex = true;
            shoulder.transform.SetParent(piece.transform);
            shoulder.transform.localPosition = new Vector3(-12f, 0f, 0f);
            shoulder.transform.localScale = new Vector3(10f, 30f, 6f);
            Sphere(piece, "Relay", new Vector3(8f, 28f, 0f));
            Sphere(piece, "Floating", new Vector3(0f, 10f, -20f));
            return piece;
        }

        private void Sphere(GameObject piece, string name, Vector3 at)
        {
            var sphere = Track(new GameObject(name)).AddComponent<SphereCollider>();
            sphere.radius = 5f;
            sphere.transform.SetParent(piece.transform);
            sphere.transform.localPosition = at;
        }

        private static SectorBuildContext Context(Sector sector, SectorEntry row) =>
            new(null, null, false, sector, default, row: row);

        private static void Wire(ListeningArc arc, Faction faction, GameObject piece, UpdatingAsteroidField field)
        {
            using var serialized = new SerializedObject(arc);
            serialized.FindProperty("faction").objectReferenceValue = faction;
            serialized.FindProperty("piece").objectReferenceValue = piece;
            serialized.FindProperty("field").objectReferenceValue = field;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }
    }
}
