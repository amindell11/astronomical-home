using System.Linq;
using Asteroids;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors.Scenery
{
    [TestFixture]
    [Category("Sectors")]
    public class ShoalWreckFieldEditModeTests
    {
        private const string FieldPath = "Assets/Prefabs/World/Shoal Wreck Field.prefab";
        private const string SectorPath = "Assets/Prefabs/Sectors/Run/ShoalSector.prefab";
        private const string PlayerHullPath = "Assets/Prefabs/Ships/Crimson.prefab";
        private GameObject field;
        private float shipRadius;
        private int coverMask;

        [SetUp]
        public void SetUp()
        {
            var hull = (GameObject)AssetDatabase.LoadMainAssetAtPath(PlayerHullPath);
            shipRadius = hull.transform.Find("ShipBody").GetComponent<SphereCollider>().radius;
            coverMask = LayerIds.Mask(LayerIds.Asteroid);
            field = Object.Instantiate((GameObject)AssetDatabase.LoadMainAssetAtPath(FieldPath));
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (field) Object.DestroyImmediate(field);
        }

        [Test]
        public void BreakerBench_StopsAPlayerSizedSweepInTheFlightPlane()
        {
            var yard = field.transform.Find("Breaker yard · cutting bench");
            var bench = OnPlane(yard.Find("Cutting cradle").position);
            var origin = bench + Vector3.up * 20f;
            Assert.That(Physics.CheckSphere(origin, shipRadius, coverMask, QueryTriggerInteraction.Ignore), Is.False);
            var hit = Sweep(origin, bench, out var contact);
            Assert.That(hit, Is.True);
            Assert.That(contact.collider.attachedRigidbody.GetComponent<FixedCover>(), Is.EqualTo(yard.GetComponent<FixedCover>()));
        }

        [Test]
        public void HaulOutDock_RailsStopShipsButTheOpenBerthAdmitsThem()
        {
            var dock = field.transform.Find("Haul-out dock · open berth to the east");
            var north = dock.Find("North rail web");
            var south = dock.Find("South rail web");
            var center = OnPlane((north.position + south.position) * 0.5f);

            var mouth = center + north.right * 18f;
            var end = center + north.right * 2f;
            Assert.That(Clear(mouth, end), Is.True, "The berth must admit the player's hull, not just a ray.");

            foreach (var rail in new[] { north, south })
            {
                var point = OnPlane(rail.position);
                var inside = point + (center - point).normalized * 4f;
                Assert.That(Physics.CheckSphere(inside, shipRadius, coverMask, QueryTriggerInteraction.Ignore), Is.False);
                Assert.That(Sweep(inside, point, out var hit), Is.True, rail.name);
                StringAssert.StartsWith(rail.name + " Collision", hit.collider.name);
            }
        }

        [Test]
        public void EveryAuthoredRepairAndModSite_StillAdmitsAPlayerSizedApproach()
        {
            var sector = ((GameObject)AssetDatabase.LoadMainAssetAtPath(SectorPath)).GetComponent<Sector>();
            var stations = sector.GetComponentsInChildren<FindStation>(true)
                .Where(station => station is RepairStation || station is ModStation).ToArray();
            Assert.That(stations, Has.Length.EqualTo(2));
            foreach (var station in stations)
            {
                using var serialized = new SerializedObject(station);
                var offsets = serialized.FindProperty("authoredOffsets");
                Assert.That(offsets.arraySize, Is.GreaterThan(0), station.name);
                var body = (FindStationBody)serialized.FindProperty("body").objectReferenceValue;
                var zone = body.Zone.GetComponent<SphereCollider>();
                var radius = zone.radius * Mathf.Abs(zone.transform.lossyScale.x);

                for (var i = 0; i < offsets.arraySize; i++)
                {
                    var center = GamePlane.PlanePointToWorld(sector.StartPoint + offsets.GetArrayElementAtIndex(i).vector2Value);
                    Assert.That(Enumerable.Range(0, 16).Any(step =>
                    {
                        var angle = step * Mathf.PI / 8f;
                        var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                        return Clear(center + dir * (radius + 8f), center + dir * (radius - shipRadius));
                    }), Is.True, $"{station.name} site {center}: no player-sized approach enters its trigger.");
                }
            }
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
