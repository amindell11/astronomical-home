using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Phases;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors.Scenery
{
    [TestFixture]
    [Category("Sectors")]
    public class BastionShieldRingEditModeTests
    {
        private const string SectorPath = "Assets/Prefabs/Sectors/Run/BastionSector.prefab";
        private Sector sector;

        [TearDown]
        public void TearDown()
        {
            if (sector) Object.DestroyImmediate(sector.gameObject);
        }

        [Test]
        public void ShieldRing_ClosesAroundTheStronghold()
        {
            sector = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Sector>(SectorPath));
            Physics.SyncTransforms();
            var spine = sector.Module<PhaseSpineModule>();
            var origin = GamePlane.PlanePointToWorld(spine.StrongholdPosition(sector));
            var ring = sector.transform.Find("Bastion Shield Ring");
            var mask = LayerIds.Mask(LayerIds.Asteroid);
            for (var degree = 0; degree < 360; degree++)
            {
                var radians = degree * Mathf.Deg2Rad;
                var direction = GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)));
                Assert.That(Physics.Raycast(origin, direction, out var hit, 50f, mask, QueryTriggerInteraction.Ignore)
                    && hit.collider.transform.IsChildOf(ring),
                    $"A flight-plane ray at {degree} degrees from the stronghold misses the shield ring within 50 units.");
            }
        }
    }
}
