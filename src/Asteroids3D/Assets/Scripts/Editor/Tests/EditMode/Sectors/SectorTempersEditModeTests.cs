using System.Collections.Generic;
using System.Linq;
using AI;
using AI.Pilots;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using UnityEditor;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorTempersEditModeTests
    {
        private static IEnumerable<string> FactionPaths() =>
            AssetDatabase.FindAssets($"t:{nameof(Faction)}").Select(AssetDatabase.GUIDToAssetPath);

        [TestCaseSource(nameof(FactionPaths))]
        public void EveryPilotAFactionSends_CarriesATemperAndItsFlightSettings(string path)
        {
            var faction = AssetDatabase.LoadAssetAtPath<Faction>(path);
            foreach (var pilot in new[] { faction.Rival.pilot, faction.Minion.pilot, faction.ElitePilot })
            {
                var brain = pilot.GetComponent<Pilot>();
                Assert.IsTrue(brain && brain.AuthoredTemper, $"{pilot.name} flies with no personality.");
                Assert.IsTrue(pilot.GetComponent<Navigator>().mpcSettings, $"{pilot.name} flies on untuned defaults.");
            }
        }
    }
}
