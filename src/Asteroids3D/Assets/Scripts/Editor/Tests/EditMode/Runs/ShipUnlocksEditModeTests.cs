using System;
using System.Collections.Generic;
using System.IO;
using Game.Dev;
using Game.Player.Recorders;
using Game.Runs;
using NUnit.Framework;
using Ships;
using UnityEditor;

namespace Tests.EditMode.Runs
{
    /// <summary>Ship unlocks over a temp run-record file: only an elite the player killed earns the ship that chassis maps to, a missing file earns nothing, a claim raises one unlock per ship ever, and the editor switch earns every ship.</summary>
    [Category("Bootstrap")]
    public class ShipUnlocksEditModeTests
    {
        private static readonly IReadOnlyDictionary<string, string> EmptyMap = new Dictionary<string, string>();

        private string dir;
        private string path;
        private bool hadUnlockAll;
        private bool unlockAll;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ship-unlocks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, "run-records.jsonl");
            hadUnlockAll = EditorPrefs.HasKey(ShipUnlocks.UnlockAllPref);
            unlockAll = EditorPrefs.GetBool(ShipUnlocks.UnlockAllPref, false);
            EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (hadUnlockAll) EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, unlockAll);
            else EditorPrefs.DeleteKey(ShipUnlocks.UnlockAllPref);
            Directory.Delete(dir, true);
        }

        private static Ship ShipAsset(string name)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>($"Assets/Prefabs/Ships/{name}.prefab");
            Assert.IsNotNull(ship, $"ship prefab {name} loads");
            return ship;
        }

        private static SpawnRow Spawn(string chassis, bool elite, bool killedByPlayer) => new()
        {
            loadout = new LoadoutRow { chassis = chassis },
            elite = elite,
            killedByPlayer = killedByPlayer,
        };

        private static string Line(params SpawnRow[] spawns) =>
            new RunRecord { schema = RunRecord.SchemaId, spawns = new List<SpawnRow>(spawns) }.ToJsonLine();

        private ShipUnlocks Read(IReadOnlyDictionary<string, string> unlockedByElite, params string[] lines)
        {
            File.WriteAllLines(path, lines);
            var unlocks = new ShipUnlocks(path, unlockedByElite);
            unlocks.Read();
            return unlocks;
        }

        [Test]
        public void Read_EarnsOnlyTheEliteChassisThePlayerKilled()
        {
            var unlocks = Read(EmptyMap, Line(
                Spawn("Valis", elite: true, killedByPlayer: true),
                Spawn("Nightshade", elite: true, killedByPlayer: false),
                Spawn("Bulwark", elite: false, killedByPlayer: true)));

            Assert.IsTrue(unlocks.Earned(ShipAsset("Valis")), "an elite the player killed earns its chassis");
            Assert.IsFalse(unlocks.Earned(ShipAsset("Nightshade")), "an elite someone else killed earns nothing");
            Assert.IsFalse(unlocks.Earned(ShipAsset("Bulwark")), "a regular ship's kill earns nothing");
        }

        [Test]
        public void Read_MissingFile_EarnsNothing()
        {
            var unlocks = new ShipUnlocks(path, EmptyMap);
            unlocks.Read();

            Assert.IsFalse(unlocks.Earned(ShipAsset("Valis")));
        }

        [Test]
        public void Claim_RaisesOneUnlockPerChassis_FirstOfAnyOnlyForTheFirst()
        {
            var unlocks = new ShipUnlocks(path, EmptyMap);
            unlocks.Read();
            var raised = new List<ShipUnlocked>();
            unlocks.Unlocked += raised.Add;

            unlocks.Claim(new SpawnLog.EliteKill(0, "shoal", "Valis"));
            unlocks.Claim(new SpawnLog.EliteKill(0, "shoal", "Valis"));
            unlocks.Claim(new SpawnLog.EliteKill(1, "veil", "Nightshade"));

            Assert.AreEqual(2, raised.Count, "a chassis unlocks once");
            Assert.AreEqual("Valis", raised[0].Chassis);
            Assert.AreEqual(0, raised[0].SectorIndex);
            Assert.AreEqual("shoal", raised[0].FactionId);
            Assert.IsTrue(raised[0].FirstOfAny);
            Assert.AreEqual("Nightshade", raised[1].Chassis);
            Assert.AreEqual(1, raised[1].SectorIndex);
            Assert.AreEqual("veil", raised[1].FactionId);
            Assert.IsFalse(raised[1].FirstOfAny);
            Assert.IsTrue(unlocks.Earned(ShipAsset("Nightshade")), "a claimed chassis is earned at once");
        }

        [Test]
        public void Claim_WhenAllShipsAreAvailable_DoesNotAnnounceAnUnlock()
        {
            var unlocks = new ShipUnlocks(path, EmptyMap, unlockAll: true);
            var raised = new List<ShipUnlocked>();
            unlocks.Unlocked += raised.Add;

            unlocks.Claim(new SpawnLog.EliteKill(0, "shoal", "Valis"));

            Assert.IsEmpty(raised);
        }

        [Test]
        public void Claim_OfAChassisEarnedFromTheStore_RaisesNothing()
        {
            var unlocks = Read(EmptyMap, Line(Spawn("Valis", elite: true, killedByPlayer: true)));
            var raised = new List<ShipUnlocked>();
            unlocks.Unlocked += raised.Add;

            unlocks.Claim(new SpawnLog.EliteKill(0, "shoal", "Valis"));

            Assert.IsEmpty(raised);
        }

        [Test]
        public void MappedElite_EarnsTheUnlockedShip_AndClaimRaisesIt()
        {
            var map = new Dictionary<string, string> { ["ValisElite"] = "Valis" };
            var fromRecord = Read(map,
                Line(Spawn("ValisElite", elite: true, killedByPlayer: true)));

            Assert.IsTrue(fromRecord.Earned(ShipAsset("Valis")), "a mapped elite earns the unlocked ship");
            Assert.IsFalse(fromRecord.Earned(ShipAsset("ValisElite")), "the elite chassis is not the unlock");

            var claimed = new ShipUnlocks(Path.Combine(dir, "claim.jsonl"), map);
            var raised = new List<ShipUnlocked>();
            claimed.Unlocked += raised.Add;
            claimed.Claim(new SpawnLog.EliteKill(0, "shoal", "ValisElite"));

            Assert.AreEqual(1, raised.Count, "the claim raises one unlock");
            Assert.AreEqual("Valis", raised[0].Chassis);
        }

        [Test]
        public void UnlockAll_FlipsAllUnlocked_PersistsAcrossRead_AndWritesNoRecord()
        {
            var unlocks = new ShipUnlocks(path, EmptyMap);
            unlocks.Read();
            Assert.IsFalse(unlocks.AllUnlocked, "test premise: the session starts locked");
            Assert.IsFalse(unlocks.Earned(ShipAsset("Valis")));
            Assert.IsFalse(unlocks.Earned(ShipAsset("Crimson")));

            unlocks.UnlockAll();

            Assert.IsTrue(unlocks.AllUnlocked);
            Assert.IsTrue(unlocks.Earned(ShipAsset("Valis")), "an unearned ship is earned for the session");
            Assert.IsTrue(unlocks.Earned(ShipAsset("Crimson")), "a ship no elite earns is earned for the session");
            unlocks.Read();
            Assert.IsTrue(unlocks.AllUnlocked, "reading the store does not clear the session unlock");
            Assert.IsTrue(unlocks.Earned(ShipAsset("Valis")));
            Assert.IsTrue(unlocks.Earned(ShipAsset("Crimson")));
            Assert.IsFalse(File.Exists(path), "the session unlock writes no record");
        }

        [TestCase(new[] { "game", "-batchmode" }, false)]
        [TestCase(new[] { "game", "-unlock-all-ships", "-batchmode" }, true)]
        [TestCase(new[] { "game", "-UNLOCK-ALL-SHIPS" }, true)]
        public void UnlockAllShips_FollowsTheLaunchFlagOrTheEditorSwitch_AndLeavesTheFileMissing(string[] args, bool earned)
        {
            var unlocks = new ShipUnlocks(path, EmptyMap, LaunchArgs.UnlockAllShips(args));
            unlocks.Read();

            Assert.AreEqual(earned, unlocks.Earned(ShipAsset("Valis")));

            EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, true);
            Assert.IsTrue(unlocks.Earned(ShipAsset("Valis")), "the editor switch");
            Assert.IsFalse(File.Exists(path), "neither writes a record");
        }
    }
}
