using System.Collections;
using Combat.Targeting;
using NUnit.Framework;
using Ships.Presentation;
using Ships.Visuals;
using Substrate;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("UI")]
    public sealed class MinimapShipMarkerPlayModeTests
    {
        private GameObject ship;
        private MinimapShipMarker marker;

        [SetUp]
        public void SetUp()
        {
            ship = new GameObject("Vanguard(Clone)");
            var quad = new GameObject("MinimapMarker", typeof(MeshFilter), typeof(MeshRenderer));
            quad.transform.SetParent(ship.transform, false);
            marker = quad.AddComponent<MinimapShipMarker>();
        }

        [TearDown]
        public void TearDown() => Object.Destroy(ship);

        [Test]
        public void Bind_MovesOnlyAnEnemysMarkerToTheEnemyLayer()
        {
            Assert.That(LayerIds.MinimapEnemy, Is.GreaterThan(0), "test premise: the enemy minimap layer exists");
            Bind(new LockChannel(), isPlayer: true);
            Assert.AreEqual(0, marker.gameObject.layer, "the player keeps the authored layer");
            Bind(new LockChannel(), isPlayer: false);
            Assert.AreEqual(LayerIds.MinimapEnemy, marker.gameObject.layer);
        }

        [UnityTest]
        public IEnumerator EnemyMarker_HidesWhileConcealed()
        {
            var drawn = marker.GetComponent<MeshRenderer>();
            var lockChannel = new LockChannel();
            Bind(lockChannel, isPlayer: false);
            lockChannel.Conceal();
            yield return null;
            Assert.IsFalse(drawn.enabled);
            lockChannel.Reveal();
            yield return null;
            Assert.IsTrue(drawn.enabled);
        }

        private void Bind(LockChannel lockChannel, bool isPlayer) =>
            marker.Bind(new ShipView(ship.transform, null, null, lockChannel, isPlayer));
    }
}
