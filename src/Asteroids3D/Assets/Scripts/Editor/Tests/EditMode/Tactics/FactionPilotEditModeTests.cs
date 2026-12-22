#if UNITY_EDITOR
using System.Collections.Generic;
using AI;
using AI.Pilots;
using AI.Tactics;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using UnityEditor;

namespace Tests.EditMode.Tactics
{
    [Category("AI")]
    public class FactionPilotEditModeTests
    {
        [Test]
        public void EveryPilotAFactionFlies_HuntsWithItsTemperSearchAndAim()
        {
            foreach (var faction in Factions())
                foreach (var flight in new[] { faction.Rival.pilot, faction.Minion.pilot, faction.ElitePilot })
                {
                    var pilot = flight.GetComponent<Pilot>();
                    Assert.IsTrue(pilot, $"{flight.name} has no pilot to decide for it");
                    Assert.IsTrue(pilot.LiveTargeting, $"{flight.name} never picks a target");
                    Assert.IsTrue(pilot.AuthoredTemper, $"{flight.name} names no temper");
                    Assert.IsTrue(pilot.searchSettings, $"{flight.name} cannot search for a hidden target");
                    Assert.IsTrue(flight.GetComponent<Gunner>(), $"{flight.name} never fires");
                    Assert.IsTrue(((AIFlight)flight).aimSettings, $"{flight.name} aims without settings");
                }
        }

        [Test]
        public void NoFactionsElite_LeavesAHopelessFight()
        {
            var hopeless = new FightOutlook(-1f, criticalHull: true, targetShieldPct: 100f);
            foreach (var faction in Factions())
            {
                var temper = faction.ElitePilot.GetComponent<Pilot>().AuthoredTemper;
                var stance = StanceMemory.Initial(temper.minimumHold);
                for (var second = 0; second < 60; second++)
                {
                    stance = StanceRules.Next(in stance, in hopeless, temper, 1f);
                    Assert.That(stance.stance, Is.Not.EqualTo(TacticalStance.Withdraw)
                        .And.Not.EqualTo(TacticalStance.JumpOut), faction.name);
                }
            }
        }

        private static List<Faction> Factions()
        {
            var factions = new List<Faction>();
            foreach (var guid in AssetDatabase.FindAssets("t:Faction", new[] { "Assets/Settings/Factions" }))
                factions.Add(AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid)));
            Assert.IsNotEmpty(factions);
            return factions;
        }
    }
}
#endif
