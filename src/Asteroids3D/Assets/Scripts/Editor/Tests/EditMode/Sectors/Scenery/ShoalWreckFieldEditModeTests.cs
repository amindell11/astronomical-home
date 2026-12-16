using Asteroids;
using NUnit.Framework;
using Substrate;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors.Scenery
{
    [TestFixture]
    [Category("Sectors")]
    public class ShoalWreckFieldEditModeTests
    {
        private const string FieldPath = "Assets/Prefabs/World/Shoal Wreck Field.prefab";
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
        public void HaulOutDock_TheOpenBerthAdmitsAPlayerSizedHull()
        {
            var dock = field.transform.Find("Haul-out dock · open berth to the east");
            var north = dock.Find("North rail web");
            var south = dock.Find("South rail web");
            var center = OnPlane((north.position + south.position) * 0.5f);

            var mouth = center + north.right * 18f;
            var end = center + north.right * 2f;
            Assert.That(Clear(mouth, end), Is.True, "The berth must admit the player's hull, not just a ray.");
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
