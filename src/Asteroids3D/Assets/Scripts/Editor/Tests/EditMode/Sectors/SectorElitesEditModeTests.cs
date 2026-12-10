using System.Linq;
using AI;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using UnityEditor;
using Object = UnityEngine.Object;
using Game.Preview;
using Substrate.Sessions;

namespace Tests.EditMode.Sectors
{
    /// <summary>The shipped run and hangar offer, read as assets: each trial run sector, dealt in written order, ends at an elite flown from its own faction and owned by its layout's wave director, which names its profile, all three trial elites escalating, each faction's elite pilot on that faction's squad MPC with no limp threshold, the HUD fixtures at none, and the hangar offers Vanguard as its starter and Crimson locked, since no trial faction's elite flies it.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorElitesEditModeTests
    {
        private const string HangarOfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";

        [TestCase(0, "shoal", true)]
        [TestCase(1, "bastion", true)]
        [TestCase(2, "veil", true)]
        public void TrialPosition_EndsAtAnEliteOfItsOwnFaction(int index, string factionId, bool escalates)
        {
            var dealt = Load<SectorRun>(RunPath).InOrder()[index];
            var prefab = dealt.Layout;
            var director = prefab.Spawners.OfType<WaveDirector>().Single();
            var encounter = (EliteEncounter)Field(director, "elite");
            Assert.IsNotNull(encounter, $"position {index}'s wave director owns an elite");

            var faction = (SectorFaction)Field(encounter, "faction");
            Assert.AreSame(prefab.Module<SectorFaction>(), faction, "the elite flies the sector's own faction");
            Assert.AreEqual(factionId, dealt.Faction.id);

            var profile = (EliteProfile)Field(director, "eliteProfile");
            Assert.IsNotNull(profile);
            Assert.DoesNotThrow(profile.Validate);
            Assert.AreEqual(escalates, profile.Escalation.Length > 0);

            var factionName = char.ToUpperInvariant(factionId[0]) + factionId.Substring(1);
            Assert.AreEqual(factionName, dealt.Faction.name, "the faction asset is named for its MPC");
            var pilot = dealt.Faction.ElitePilot;
            var navigator = pilot.GetComponent<Navigator>();
            Assert.IsNotNull(navigator, $"{factionId}'s elite pilot carries a navigator");
            var settings = navigator.mpcSettings;
            Assert.IsNotNull(settings, $"{factionId}'s elite pilot names MPC settings");
            Assert.Greater(settings.wSquadRing, 0f, $"{factionId}'s elite pilot flies the squad ring");
            Assert.AreEqual($"Assets/Settings/AI/MPC/MpcSettings_{factionName}.asset",
                AssetDatabase.GetAssetPath(settings), $"{factionId}'s elite pilot uses its faction MPC");
            using var flight = new SerializedObject(pilot);
            Assert.AreEqual(0f, flight.FindProperty("limpBelowHull").floatValue,
                $"{factionId}'s elite pilot never limps");
        }

        [TestCase("HudQuietSector")]
        [TestCase("HudExtractionSector")]
        public void HudFixtureSector_HasNoElite(string sector)
        {
            var prefab = Load<Sector>($"Assets/Prefabs/Sectors/Preview/{sector}.prefab");
            var director = PreviewHostBootstrap.FixtureSector(sector).Layout.Spawners.OfType<WaveDirector>().Single();
            Assert.AreSame(prefab, PreviewHostBootstrap.FixtureSector(sector).Layout, "test premise: the fixture flies the prefab");
            Assert.IsNull(Field(director, "elite"));
            Assert.IsNull(Field(director, "eliteProfile"), "and its wave director names no elite profile");
        }

        [Test]
        public void HangarOffer_StartsOnVanguard_AndOffersCrimsonThatNoEliteUnlocks()
        {
            var offer = Load<ItemSubset>(HangarOfferPath);
            var crimson = Load<Ship>("Assets/Prefabs/Ships/Crimson.prefab");
            Assert.AreSame(Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"), offer.starter);
            CollectionAssert.Contains(offer.ships, offer.starter, "the starter is an offered ship");
            CollectionAssert.Contains(offer.ships, crimson, "Crimson is offered, shown locked");
            foreach (var sector in Load<SectorRun>(RunPath).Sectors)
                Assert.AreNotSame(crimson, sector.Faction.Unlocks, $"{sector.name}'s elite would unlock Crimson");
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"asset missing at {path}");
            return asset;
        }

        private static Object Field(Object owner, string field)
        {
            using var serialized = new SerializedObject(owner);
            var value = serialized.FindProperty(field).objectReferenceValue;
            return value ? value : null;
        }
    }
}
