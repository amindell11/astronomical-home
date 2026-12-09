using System.Linq;
using Asteroids;
using NUnit.Framework;
using Objectives;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors.Scenery
{
    [TestFixture]
    [Category("Sectors")]
    public class BastionSectorFieldEditModeTests
    {
        private const string FieldPath = "Assets/Prefabs/World/Bastion Sector Field.prefab";
        private const string SectorPath = "Assets/Prefabs/Sectors/Run/BastionSector.prefab";
        private const string SceneryPath = "Assets/Settings/Factions/BastionScenery.asset";
        private const string PlayerHullPath = "Assets/Prefabs/Ships/Crimson.prefab";
        private const float ThickestHullClearance = 4f;
        private GameObject field;
        private Sector sector;
        private float shipRadius;
        private int coverMask;

        [SetUp]
        public void SetUp()
        {
            var hull = (GameObject)AssetDatabase.LoadMainAssetAtPath(PlayerHullPath);
            shipRadius = hull.transform.Find("ShipBody").GetComponent<SphereCollider>().radius;
            coverMask = LayerIds.Mask(LayerIds.Asteroid);
            sector = ((GameObject)AssetDatabase.LoadMainAssetAtPath(SectorPath)).GetComponent<Sector>();
            field = Object.Instantiate((GameObject)AssetDatabase.LoadMainAssetAtPath(FieldPath));
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (field) Object.DestroyImmediate(field);
        }

        [Test]
        public void StartPoint_LeavesARoomyClearingInTheCover()
        {
            var start = GamePlane.PlanePointToWorld(sector.StartPoint);
            Assert.That(Physics.CheckSphere(start, 20f, coverMask, QueryTriggerInteraction.Ignore), Is.False);
        }

        [Test]
        public void TheWholeField_IsFlyOverBackground_WithNoColliderOrFixedCover()
        {
            Assert.That(field.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(field.GetComponentsInChildren<FixedCover>(true), Is.Empty);
        }

        [Test]
        public void EveryPiece_SitsBehindTheThickestFlownHull()
        {
            var pieces = field.GetComponentsInChildren<Renderer>(true);
            Assert.That(pieces, Is.Not.Empty);
            Assert.That(pieces.Where(piece => piece.bounds.min.z < ThickestHullClearance)
                .Select(piece => $"{piece.name} {piece.bounds.min.z}"), Is.Empty);
        }

        [Test]
        public void Field_HoldsAllAuthoredFormations()
        {
            Assert.That(field.transform.childCount, Is.EqualTo(183));
        }

        [TestCase("Fortress home rock")]
        [TestCase("Split crag berth")]
        [TestCase("Shielded homes")]
        [TestCase("Casting furnace")]
        [TestCase("Crescent wreck")]
        [TestCase("Box girder hulk")]
        [TestCase("Shoal supply freighter")]
        public void Formation_LetsAPlayerSizedSweepCrossItsCore(string formation)
        {
            var bounds = field.transform.Find(formation).GetComponentInChildren<Renderer>().bounds;
            var core = OnPlane(bounds.center);
            var reach = bounds.extents.magnitude + 10f;
            Assert.That(Clear(core + Vector3.left * reach, core + Vector3.right * reach), Is.True, $"{formation}: across");
            Assert.That(Clear(core + Vector3.down * reach, core + Vector3.up * reach), Is.True, $"{formation}: along");
        }

        [Test]
        public void Scenery_CarriesGraniteSpritesClustersAndBothLocaleTints()
        {
            var scenery = AssetDatabase.LoadAssetAtPath<SectorScenery>(SceneryPath);
            Assert.That(scenery, Is.Not.Null);
            Assert.That(scenery.rocks, Has.Length.EqualTo(7));
            foreach (var sprite in scenery.rocks)
                Assert.That(sprite, Is.Not.Null);
            Assert.That(scenery.clusters, Has.Length.EqualTo(96));
            Assert.That(scenery.material, Is.Not.Null);
            Assert.That(scenery.localeTints, Has.Length.EqualTo(sector.Locales.Count));
            foreach (var locale in sector.Locales)
                Assert.That(scenery.localeTints.Count(entry => entry.locale == locale), Is.EqualTo(1), locale.name);
            var oxblood = scenery.localeTints.Single(entry => entry.locale.name == "OxbloodDusk").tint;
            var basalt = scenery.localeTints.Single(entry => entry.locale.name == "BasaltEclipse").tint;
            Assert.That(oxblood, Is.Not.EqualTo(basalt));
        }

        [Test]
        public void EveryAuthoredStationAndGateSite_AdmitsAPlayerSizedApproach()
        {
            var sites = new System.Collections.Generic.List<(string name, Vector3 center, float radius)>();
            foreach (var (station, expected) in new (FindStation, int)[]
                     {
                         (sector.GetComponentInChildren<RepairStation>(true), 2),
                         (sector.GetComponentInChildren<ModStation>(true), 2),
                         (sector.GetComponentInChildren<Armory>(true), 1)
                     })
            {
                Assert.That(station, Is.Not.Null);
                using var serialized = new SerializedObject(station);
                var offsets = serialized.FindProperty("authoredOffsets");
                Assert.That(offsets.arraySize, Is.EqualTo(expected), station.name);
                var body = (FindStationBody)serialized.FindProperty("body").objectReferenceValue;
                var zone = body.Zone.GetComponent<SphereCollider>();
                var radius = zone.radius * Mathf.Abs(zone.transform.lossyScale.x);
                for (var i = 0; i < offsets.arraySize; i++)
                    sites.Add((station.name,
                        GamePlane.PlanePointToWorld(sector.StartPoint + offsets.GetArrayElementAtIndex(i).vector2Value), radius));
            }

            using (var spine = new SerializedObject(sector.GetComponentInChildren<PhaseSpineModule>(true)))
            {
                var gate = (FixedJumpGate)spine.FindProperty("jumpGate").objectReferenceValue;
                Assert.That(gate, Is.Not.Null, "Bastion sets a fixed jump gate");
                Assert.That(gate.name, Is.EqualTo("Bastion Jump Gate"));
                var trigger = gate.GetComponent<SphereCollider>();
                sites.Add((gate.name, OnPlane(sector.transform.TransformPoint(gate.transform.localPosition)),
                    trigger.radius * Mathf.Abs(gate.transform.lossyScale.x)));
            }

            foreach (var (name, center, radius) in sites)
                Assert.That(Enumerable.Range(0, 16).Any(step =>
                {
                    var angle = step * Mathf.PI / 8f;
                    var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    return Clear(center + dir * (radius + 8f), center + dir * (radius - shipRadius));
                }), Is.True, $"{name} site {center}: no player-sized approach enters its trigger.");
        }

        private bool Clear(Vector3 from, Vector3 to) =>
            !Physics.CheckSphere(from, shipRadius, coverMask, QueryTriggerInteraction.Ignore)
            && !Physics.CheckSphere(to, shipRadius, coverMask, QueryTriggerInteraction.Ignore)
            && !Sweep(from, to, out _);

        private bool Sweep(Vector3 from, Vector3 to, out RaycastHit hit) =>
            Physics.SphereCast(from, shipRadius, (to - from).normalized, out hit, Vector3.Distance(from, to),
                coverMask, QueryTriggerInteraction.Ignore);

        private static Vector3 OnPlane(Vector3 point) => new(point.x, point.y, 0f);
    }
}
