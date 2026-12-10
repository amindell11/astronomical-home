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
        public void FlyOverPaintedMaterials_DoNotWriteContourMask()
        {
            var paintShader = Shader.Find("Astronomical/Drawn/Paint");
            var materials = field.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material != null && material.shader == paintShader)
                .Distinct()
                .ToArray();
            Assert.That(materials, Is.Not.Empty);
            foreach (var material in materials)
                Assert.That(material.GetFloat("_ContourMaskWrite"), Is.EqualTo(0f),
                    $"{material.name} writes the contour stencil.");
        }

        [Test]
        public void FlyOverPaintedMaterials_KeepFullSaturation_WithCompressedContrastAndSubtleCastShadows()
        {
            var paintShader = Shader.Find("Astronomical/Drawn/Paint");
            var materials = field.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material != null && material.shader == paintShader)
                .Distinct()
                .ToArray();
            Assert.That(materials, Is.Not.Empty);
            foreach (var material in materials)
            {
                Assert.That(material.GetFloat("_PaintSaturation"), Is.EqualTo(1f), material.name);
                Assert.That(material.GetFloat("_SpecularStrength"), Is.EqualTo(0f), material.name);
                Assert.That(material.GetFloat("_CastShadowStrength"), Is.LessThanOrEqualTo(0.2f), material.name);
                Assert.That(material.GetFloat("_EmissionStrength"), Is.LessThanOrEqualTo(0.5f), material.name);
            }
        }

        [Test]
        public void EveryPiece_SitsBehindTheThickestFlownHull()
        {
            var pieces = field.GetComponentsInChildren<Renderer>(true);
            Assert.That(pieces, Is.Not.Empty);
            Assert.That(pieces.Where(piece => WorldBounds(piece).min.z < ThickestHullClearance)
                .Select(piece => $"{piece.name} {WorldBounds(piece).min.z}"), Is.Empty);
        }

        [Test]
        public void Field_HoldsAllAuthoredFormations()
        {
            Assert.That(field.transform.childCount, Is.EqualTo(183));
        }

        [Test]
        public void Field_KeepsParkedPropShipsInactiveWhileStructuresAndWrecksStayActive()
        {
            var children = Enumerable.Range(0, field.transform.childCount)
                .Select(i => field.transform.GetChild(i).gameObject)
                .ToArray();
            Assert.That(children.Count(child => !child.activeSelf), Is.EqualTo(63));
            Assert.That(children.Count(child => child.activeSelf), Is.EqualTo(120));
            Assert.That(field.transform.Find("Shoal supply freighter").gameObject.activeSelf, Is.False);
            Assert.That(field.transform.Find("West picket lead").gameObject.activeSelf, Is.False);
            Assert.That(field.transform.Find("Fortress home rock").gameObject.activeSelf, Is.True);
            Assert.That(field.transform.Find("Crescent wreck").gameObject.activeSelf, Is.True);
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
            var bounds = WorldBounds(field.transform.Find(formation).GetComponentInChildren<Renderer>(true));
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
        public void BastionLocales_AuthorDistinctBackgroundVeils()
        {
            var oxblood = sector.Locales.Single(locale => locale.name == "OxbloodDusk");
            var basalt = sector.Locales.Single(locale => locale.name == "BasaltEclipse");
            using var oxbloodObject = new SerializedObject(oxblood);
            using var basaltObject = new SerializedObject(basalt);
            var oxbloodStrength = oxbloodObject.FindProperty("lighting.backgroundVeilStrength").floatValue;
            var basaltStrength = basaltObject.FindProperty("lighting.backgroundVeilStrength").floatValue;
            var oxbloodColor = oxbloodObject.FindProperty("lighting.backgroundVeilColor").colorValue;
            var basaltColor = basaltObject.FindProperty("lighting.backgroundVeilColor").colorValue;
            Assert.That(oxbloodStrength, Is.GreaterThan(0f), oxblood.name);
            Assert.That(basaltStrength, Is.GreaterThan(0f), basalt.name);
            Assert.That(oxbloodColor, Is.Not.EqualTo(basaltColor));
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

        private static Bounds WorldBounds(Renderer piece)
        {
            if (piece.gameObject.activeInHierarchy)
                return piece.bounds;
            var local = piece.GetComponent<MeshFilter>().sharedMesh.bounds;
            var matrix = piece.transform.localToWorldMatrix;
            var world = new Bounds(matrix.MultiplyPoint3x4(local.min), Vector3.zero);
            for (var x = 0; x < 2; x++)
                for (var y = 0; y < 2; y++)
                    for (var z = 0; z < 2; z++)
                        world.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(
                            x == 0 ? local.min.x : local.max.x,
                            y == 0 ? local.min.y : local.max.y,
                            z == 0 ? local.min.z : local.max.z)));
            return world;
        }
    }
}
