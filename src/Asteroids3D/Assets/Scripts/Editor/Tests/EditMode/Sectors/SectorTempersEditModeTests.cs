using AI.Pilots;
using AI.Tactics;
using NUnit.Framework;
using Ships.Command;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorTempersEditModeTests
    {
        [Test]
        public void EachFactionsRivalAndMinion_HasAPilotWhoseBrainCarriesATemper()
        {
            foreach (var id in new[] { "Shoal", "Veil", "Bastion" })
            {
                var faction = Load(id);
                AssertTemper(faction.Rival.pilot, $"{id} rival");
                AssertTemper(faction.Minion.pilot, $"{id} minion");
                Assert.AreNotSame(faction.Rival.ship, faction.Minion.ship, $"{id} minion flies its own chassis");
                Assert.IsFalse(faction.Minion.ship.Shield, $"{id} minion has no shield");
                Assert.AreEqual($"Assets/Prefabs/Pilots/Factions/{id}MinionPilot.prefab",
                    AssetDatabase.GetAssetPath(faction.Minion.pilot), id);
                Assert.AreEqual($"Assets/Settings/AI/Tactics/Factions/{id}MinionTemper.asset",
                    AssetDatabase.GetAssetPath(TemperOf(faction.Minion.pilot)), id);
                Assert.IsTrue(new SerializedObject(faction.Minion.pilot).FindProperty("suppressKeystone").boolValue,
                    $"{id} minion holds its keystone");
            }
        }

        [Test]
        public void OneFactionsTwoRanks_FlyDifferentPilotPrefabs()
        {
            var faction = Load("Shoal");

            Assert.AreNotSame(faction.Rival.pilot, faction.Minion.pilot);
            Assert.IsTrue(faction.Minion.ship, "the minion names its chassis");
        }

        [Test]
        public void BothTempersOfAFaction_ShareOneWoundedResponse()
        {
            AssertResponse("Veil", WoundedResponse.Never);
            AssertResponse("Shoal", WoundedResponse.JumpOut);
            AssertResponse("Bastion", WoundedResponse.LastStand);
        }

        [Test]
        public void FactionTempers_BreakOnTheOutlookProfile()
        {
            AssertBreak("Shoal", minion: BreakBehavior.WithdrawThenJumpOut, rival: BreakBehavior.WithdrawThenJumpOut);
            AssertBreak("Veil", minion: BreakBehavior.WithdrawThenJumpOut, rival: BreakBehavior.None);
            AssertBreak("Bastion", minion: BreakBehavior.LastStand, rival: BreakBehavior.LastStand);
            foreach (var id in new[] { "Shoal", "Veil", "Bastion" })
                Assert.AreEqual(BreakBehavior.None, TemperOf(Load(id).ElitePilot).breakBehavior, $"{id} elite");
        }

        [Test]
        public void OnlyVeilsMinion_RegroupsWithoutItsLeader()
        {
            foreach (var id in new[] { "Shoal", "Veil", "Bastion" })
            {
                var faction = Load(id);
                Assert.AreEqual(id == "Veil", TemperOf(faction.Minion.pilot).regroupsWithoutLeader, $"{id} minion");
                Assert.IsFalse(TemperOf(faction.Rival.pilot).regroupsWithoutLeader, $"{id} rival");
            }
        }

        [Test]
        public void NoShippedSectorPrefab_SerializesAPatrolPilot()
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Sectors" });
            Assert.IsNotEmpty(guids, "the sector prefabs are in the tree");
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsTrue(prefab, path);
                foreach (var hunt in prefab.GetComponentsInChildren<SectorHunt>(true))
                {
                    using var serialized = new SerializedObject(hunt);
                    Assert.IsNull(serialized.FindProperty("patrolPilot"), $"{path} serializes a patrol pilot");
                }
            }
        }

        private static void AssertTemper(Flight pilot, string label)
        {
            var brain = pilot.GetComponent<Pilot>();
            Assert.IsTrue(brain, $"{label} flies an archetype brain");
            Assert.IsTrue(TemperOf(pilot), $"{label}'s pilot carries a temper");
        }

        private static void AssertBreak(string id, BreakBehavior minion, BreakBehavior rival)
        {
            var faction = Load(id);
            Assert.AreEqual(minion, TemperOf(faction.Minion.pilot).breakBehavior, $"{id} minion");
            Assert.AreEqual(rival, TemperOf(faction.Rival.pilot).breakBehavior, $"{id} rival");
        }

        private static void AssertResponse(string id, WoundedResponse response)
        {
            var faction = Load(id);
            Assert.AreEqual(response, TemperOf(faction.Rival.pilot).wounded, $"{id} rival");
            Assert.AreEqual(response, TemperOf(faction.Minion.pilot).wounded, $"{id} minion");
        }

        private static Temper TemperOf(Flight pilot)
        {
            var brain = pilot.GetComponent<Pilot>();
            Assert.IsTrue(brain, $"{pilot.name} flies an archetype brain");
            var temper = new SerializedObject(brain).FindProperty("tactics").objectReferenceValue as Temper;
            Assert.IsTrue(temper, $"{pilot.name} carries a temper");
            return temper;
        }

        private static Faction Load(string id)
        {
            var path = $"Assets/Settings/Factions/{id}.asset";
            var faction = AssetDatabase.LoadAssetAtPath<Faction>(path);
            Assert.IsNotNull(faction, $"asset missing at {path}");
            return faction;
        }
    }
}
