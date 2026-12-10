using System.Linq;
using Asteroids;
using NUnit.Framework;
using Objectives;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Phases;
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
            Assert.That(field.GetComponentsInChildren<Renderer>(true).Where(piece => piece.bounds.min.z < ThickestHullClearance)
                .Select(piece => $"{piece.name} {piece.bounds.min.z}"), Is.Empty);
        }

        [TestCase("SW Hint")]
        [TestCase("Refinery")]
        [TestCase("Siphon")]
        [TestCase("North Blade")]
        [TestCase("Arc Cliff")]
        [TestCase("Listening Relay")]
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
            foreach (var name in new[] { "Service Tethers", "Relay Power Lines" })
            {
                var tether = field.transform.Find(name);
                Assert.That(tether.GetComponentInChildren<Renderer>(), Is.Not.Null, name);
                Assert.That(tether.GetComponentsInChildren<Collider>(true), Is.Empty, name);
            }

            var notch = new Vector3(108.2f, 50.1f, 0f);
            Assert.That(Clear(new Vector3(108.2f, 25f, 0f), notch), Is.True, "into the Refinery–South Berth notch");
            Assert.That(Clear(notch, new Vector3(96f, 45.2f, 0f)), Is.True, "under the service tether across the notch");
            Assert.That(Clear(new Vector3(102.4f, 225f, 0f), new Vector3(102.4f, 195f, 0f)), Is.True,
                "across the tether between the North Blade and the North Fault");
        }

        [Test]
        public void EveryAuthoredStationAndGateSite_AdmitsAPlayerSizedApproach()
        {
            var sites = new System.Collections.Generic.List<(string name, Vector3 center, float radius)>();
            foreach (var station in new FindStation[]
                     {
                         sector.GetComponentInChildren<RepairStation>(true),
                         sector.GetComponentInChildren<ModStation>(true),
                         sector.GetComponentInChildren<Armory>(true)
                     })
            {
                using var serialized = new SerializedObject(station);
                var offsets = serialized.FindProperty("authoredOffsets");
                Assert.That(offsets.arraySize, Is.GreaterThan(0), station.name);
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
