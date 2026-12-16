using NUnit.Framework;
using Ships.Loadout;
using Substrate.Sectors;
using UnityEditor;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorElitesEditModeTests
    {
        private const string HangarOfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";

        [Test]
        public void HangarOffer_HoldsTheStarterShip_AndEveryShipARunSectorsEliteUnlocks()
        {
            var offer = AssetDatabase.LoadAssetAtPath<ItemSubset>(HangarOfferPath);
            Assert.IsTrue(offer.starter, "A new player has nothing to launch.");
            CollectionAssert.Contains(offer.ships, offer.starter);
            foreach (var path in ScratchDeals.RunSectorPaths())
                CollectionAssert.Contains(offer.ships, AssetDatabase.LoadAssetAtPath<Sector>(path).Faction.Unlocks, path);
        }
    }
}
