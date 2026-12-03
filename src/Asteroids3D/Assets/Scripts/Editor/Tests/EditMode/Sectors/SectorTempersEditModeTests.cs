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
    /// <summary>
    /// Each shipped faction's rival and minion fly pilots whose tempers are set, and the two ranks fly
    /// different pilots. The minion flies its own chassis with no shield, and its pilot never
    /// fires the keystone. Both tempers of a faction share one wounded response: Veil never, Shoal jump
    /// out, Bastion last stand. Only Veil's minion regroups when its leader dies. No sector prefab names a
    /// patrol pilot of its own.
    /// </summary>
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
