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
    public class VeilSectorFieldEditModeTests
    {
        private const string FieldPath = "Assets/Prefabs/World/Veil Sector Field.prefab";
        private const string SectorPath = "Assets/Prefabs/Sectors/Run/VeilSector.prefab";
        private const string SceneryPath = "Assets/Settings/Factions/VeilScenery.asset";
        private const string PlayerHullPath = "Assets/Prefabs/Ships/Crimson.prefab";
        // Bulwark, the thickest flown hull, spans +-3.55 about the plane.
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
        public void StartPoint_HasAClearArrivalInTheFlyOverField()
        {
            const float arrivalRadius = 25f;
            var start = sector.StartPoint;
            var pieces = field.GetComponentsInChildren<Renderer>(true);
            Assert.That(pieces, Is.Not.Empty);
            foreach (var piece in pieces)
            {
                var closest = (Vector2)piece.bounds.ClosestPoint(start);
                Assert.That(Vector2.Distance(start, closest), Is.GreaterThanOrEqualTo(arrivalRadius),
                    $"{piece.transform.parent.name} ({piece.name}) overlaps the arrival clearing.");
            }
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
            Assert.That(field.transform.childCount, Is.EqualTo(200));
        }

        [TestCase("NE spine")]
        [TestCase("NW cradle")]
        [TestCase("SW refinery")]
        [TestCase("SE arc")]
        [TestCase("SW spider")]
        [TestCase("SW Siphon Spider Cables")]
        [TestCase("Western Depth Diving Spans")]
        public void Formation_LetsAPlayerSizedSweepCrossItsCore(string formation)
        {
            var bounds = field.transform.Find(formation).GetComponentInChildren<Renderer>().bounds;
            var core = OnPlane(bounds.center);
            var reach = bounds.extents.magnitude + 10f;
            Assert.That(Clear(core + Vector3.left * reach, core + Vector3.right * reach), Is.True, $"{formation}: across");
            Assert.That(Clear(core + Vector3.down * reach, core + Vector3.up * reach), Is.True, $"{formation}: along");
        }

        [Test]
        public void Tethers_AreVisualOnly_AndShipsFlyAcrossTheirSpans()
        {
            foreach (var name in new[]
                     {
                         "SW Siphon Spider Cables",
                         "SW Siphon Shelf Dive",
                         "Western Depth Diving Spans",
                         "NW Cradle Tether Spans",
                         "NE Spine Tether Spans",
                         "NE Sunward Tether Spans",
                         "SE Arc Tether Spans"
                     })
            {
                var span = field.transform.Find(name);
                Assert.That(span, Is.Not.Null, name);
                Assert.That(span.GetComponentInChildren<Renderer>(), Is.Not.Null, name);
                Assert.That(span.GetComponentsInChildren<Collider>(true), Is.Empty, name);
            }

            var spider = OnPlane(field.transform.Find("SW spider").position);
            var refinery = OnPlane(field.transform.Find("SW refinery").position);
            Assert.That(Clear(spider, refinery), Is.True, "across the SW spider-to-refinery span");
            var dive = OnPlane(field.transform.Find("Western Depth Diving Spans").position);
            Assert.That(Clear(dive - Vector3.right * shipRadius, dive + Vector3.right * shipRadius), Is.True,
                "across the western depth-dive span");
        }

        [Test]
        public void Scenery_CarriesSlateSpritesClustersAndBothLocaleTints()
        {
            var scenery = AssetDatabase.LoadAssetAtPath<SectorScenery>(SceneryPath);
            Assert.That(scenery, Is.Not.Null);
            Assert.That(scenery.rocks, Has.Length.EqualTo(7));
            Assert.That(scenery.clusters, Has.Length.EqualTo(130));
            Assert.That(scenery.wrecks, Has.Length.EqualTo(20));
            Assert.That(scenery.wrecks.All(wreck => !wreck.useSpriteColours), Is.True);
            Assert.That(scenery.clusters.Select(cluster => cluster.depth)
                .Concat(scenery.wrecks.Select(wreck => wreck.depth)).Distinct(),
                Is.EquivalentTo(new[] { 0.18f, 0.34f, 0.5f, 0.66f, 0.82f }));
            Assert.That(scenery.material, Is.Not.Null);
            Assert.That(scenery.tint.a, Is.EqualTo(1f));
            Assert.That(scenery.haze.a, Is.EqualTo(1f));
            Assert.That(scenery.localeTints, Has.Length.EqualTo(sector.Locales.Count));
            foreach (var entry in scenery.localeTints)
            {
                Assert.That(entry.tint.a, Is.EqualTo(1f), entry.locale.name);
                Assert.That(entry.haze.a, Is.EqualTo(1f), entry.locale.name);
            }
            foreach (var locale in sector.Locales)
                Assert.That(scenery.localeTints.Count(entry => entry.locale == locale), Is.EqualTo(1), locale.name);
            var cyan = scenery.localeTints.Single(entry => entry.locale.name == "CyanAurora").tint;
            var verdant = scenery.localeTints.Single(entry => entry.locale.name == "VerdantGiant").tint;
            Assert.That(cyan, Is.Not.EqualTo(verdant));
        }

        [Test, Category("RequiresLfsPng")]
        public void Scenery_LoadsSlateAndSilhouetteSprites()
        {
            var scenery = AssetDatabase.LoadAssetAtPath<SectorScenery>(SceneryPath);
            Assert.That(scenery, Is.Not.Null);
            foreach (var sprite in scenery.rocks)
                Assert.That(sprite, Is.Not.Null);
            Assert.That(scenery.wrecks.All(wreck => wreck.sprite), Is.True);
            Assert.That(scenery.wrecks.Select(wreck => wreck.sprite).Distinct().Count(), Is.EqualTo(6));
            Assert.That(scenery.wrecks.Any(wreck => scenery.rocks.Contains(wreck.sprite)), Is.False);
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
                Assert.That(gate, Is.Not.Null, "Veil sets a fixed jump gate");
                Assert.That(gate.name, Is.EqualTo("Veil Jump Gate"));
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
