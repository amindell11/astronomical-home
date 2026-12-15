using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Damage;
using Game;
using Game.Companion;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Moments.Finds;
using Game.Runs;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Companion
{
    [Category("UI")]
    public class CompanionMomentsEditModeTests
    {
        private const string SheetPath = "Assets/Settings/Game/Companion/CompanionLines.asset";
        private const string FeelPath = "Assets/Settings/Game/Companion/CompanionFeel.asset";
        private const string GameHostPath = "Assets/Prefabs/Game/GameHost.prefab";

        private string dir;
        private string path;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "companion-moments-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, "run-records.jsonl");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        private static string Record(string outcome, int sectorsCleared, int kills, string killedBy) => new RunRecord
        {
            schema = RunRecord.SchemaId,
            endedUtc = new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc)
                .ToString(RunRecord.EndedUtcFormat, CultureInfo.InvariantCulture),
            outcome = outcome,
            sectorsCleared = sectorsCleared,
            kills = kills,
            killingBlow = new KillingBlowRow { kind = killedBy, spawn = RunRecord.NoSpawn },
        }.ToJsonLine();

        private RunStarted StartAfter(params string[] records)
        {
            File.WriteAllLines(path, records);
            return new RunStarted(PastRuns.Read(path));
        }

        [Test]
        public void FirstLaunch_SpeaksTheFirstLaunchSlot()
        {
            var moment = new RunStarted(PastRuns.Read(path));

            Assert.IsTrue(moment.FirstLaunch);
            Assert.AreEqual(RunStarted.FirstLaunchSlot, moment.Slot);
            Assert.AreEqual(1, moment.CloneNumber);
            Assert.AreEqual("1", moment.Facts["clone"]);
            Assert.AreEqual(string.Empty, moment.Facts["last_sector"]);
            Assert.AreEqual(string.Empty, moment.Facts["last_killed_by"]);
        }

        [Test]
        public void AfterABestDeath_TheBestWins()
        {
            var moment = StartAfter(Record(RunRecord.Died, 0, 1, "Laser"), Record(RunRecord.Died, 1, 1, "Missile"));

            Assert.AreEqual(RunStarted.AfterBestSlot, moment.Slot);
            Assert.AreEqual("3", moment.Facts["clone"]);
            Assert.AreEqual("2", moment.Facts["last_sector"]);
            Assert.AreEqual("Missile", moment.Facts["last_killed_by"]);
        }

        [Test]
        public void AfterADeath_SpeaksTheAfterDeathSlot()
        {
            var moment = StartAfter(Record(RunRecord.Died, 2, 1, "Laser"), Record(RunRecord.Died, 0, 1, "Railgun"));

            Assert.IsFalse(moment.FirstLaunch);
            Assert.AreEqual(RunStarted.AfterDeathSlot, moment.Slot);
            Assert.AreEqual(3, moment.CloneNumber);
            Assert.AreEqual("1", moment.Facts["last_sector"]);
            Assert.AreEqual("Railgun", moment.Facts["last_killed_by"]);
        }

        [Test]
        public void AfterAnExtraction_SpeaksTheAfterExtractionSlot()
        {
            var moment = StartAfter(Record(RunRecord.Extracted, 3, 9, string.Empty),
                Record(RunRecord.Extracted, 3, 2, string.Empty));

            Assert.AreEqual(RunStarted.AfterExtractionSlot, moment.Slot);
            Assert.AreEqual("3", moment.Facts["last_sector"]);
            Assert.AreEqual(string.Empty, moment.Facts["last_killed_by"]);
        }

        [Test]
        public void PlayerDied_QuotesItsSectorAndKiller()
        {
            var moment = new PlayerDied(2, DamageKind.Missile, "");

            Assert.AreEqual(PlayerDied.DeathSlot, moment.Slot);
            Assert.AreEqual("2", moment.Facts["sector"]);
            Assert.AreEqual("Missile", moment.Facts["killed_by"]);
        }

        [Test]
        public void PlayerDied_CarriesTheFaction()
        {
            var moment = new PlayerDied(2, DamageKind.Missile, "veil");

            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual("veil", moment.Facts["faction"]);
        }

        [Test]
        public void StationArrived_MapsEachKindToItsSlotAndCarriesTheSector()
        {
            var repair = StationArrived.On(StationKind.Repair, 2, 0.5f);
            Assert.AreEqual("station-arrived-repair", StationArrived.RepairSlot);
            Assert.AreEqual(StationArrived.RepairSlot, repair.Slot);
            Assert.AreEqual(2, repair.Sector);
            Assert.AreEqual("2", repair.Facts["sector"]);

            var mod = StationArrived.On(StationKind.Mod, 1, 0.5f);
            Assert.AreEqual("station-arrived-mod", StationArrived.ModSlot);
            Assert.AreEqual(StationArrived.ModSlot, mod.Slot);
            Assert.AreEqual("1", mod.Facts["sector"]);

            var armory = StationArrived.On(StationKind.Armory, 4, 0.5f);
            Assert.AreEqual("station-arrived-armory", StationArrived.ArmorySlot);
            Assert.AreEqual(StationArrived.ArmorySlot, armory.Slot);
            Assert.AreEqual("4", armory.Facts["sector"]);
        }

        [TestCase(1.0f, "station-arrived-repair-full")]
        [TestCase(0.69f, "station-arrived-repair")]
        [TestCase(0.5f, "station-arrived-repair")]
        [TestCase(0.3f, "station-arrived-repair")]
        [TestCase(0.29f, "station-arrived-repair-critical")]
        [TestCase(0.0f, "station-arrived-repair-critical")]
        public void StationArrived_RepairPicksItsSlotByHullBand(float hull, string slot)
        {
            var arrived = StationArrived.On(StationKind.Repair, 1, hull);

            Assert.AreEqual(slot, arrived.Slot);
            Assert.AreEqual(hull, arrived.Hull);
        }

        [TestCase(0.99f)]
        [TestCase(0.7f)]
        public void StationArrived_RepairBetweenQuietAndFull_RaisesNothing(float hull)
        {
            Assert.IsNull(StationArrived.On(StationKind.Repair, 1, hull));
        }

        [TestCase(StationKind.Mod, 1.0f, StationArrived.ModSlot)]
        [TestCase(StationKind.Mod, 0.8f, StationArrived.ModSlot)]
        [TestCase(StationKind.Mod, 0.1f, StationArrived.ModSlot)]
        [TestCase(StationKind.Armory, 1.0f, StationArrived.ArmorySlot)]
        [TestCase(StationKind.Armory, 0.8f, StationArrived.ArmorySlot)]
        [TestCase(StationKind.Armory, 0.1f, StationArrived.ArmorySlot)]
        public void StationArrived_ModAndArmoryKeepTheirSlotAtAnyHull(StationKind kind, float hull, string slot)
        {
            var arrived = StationArrived.On(kind, 1, hull);

            Assert.IsNotNull(arrived);
            Assert.AreEqual(slot, arrived.Slot);
        }

        [Test]
        public void StationArrived_UnmappedKind_ThrowsNamingTheKind()
        {
            var kind = (StationKind)99;
            var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => StationArrived.On(kind, 1, 0.5f));

            Assert.AreEqual("kind", thrown.ParamName);
            StringAssert.Contains(kind.ToString(), thrown.Message);
        }

        [Test]
        public void PatrolSpotted_CarriesTheSectorFactionAndPatrol()
        {
            var moment = new PatrolSpotted(5, "veil", new ShipId(42));

            Assert.AreEqual("patrol-spotted", PatrolSpotted.SpottedSlot);
            Assert.AreEqual(PatrolSpotted.SpottedSlot, moment.Slot);
            Assert.AreEqual(5, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual(new ShipId(42), moment.Patrol);
            Assert.AreEqual("5", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
        }

        [Test]
        public void AlarmRaised_MapsEachReasonAndKeepsANullPatrol()
        {
            var patrol = new AlarmRaised(5, "veil", HuntAlarmReason.Patrol, new ShipId(42));
            Assert.AreEqual("alarm-raised", AlarmRaised.AlarmSlot);
            Assert.AreEqual(AlarmRaised.AlarmSlot, patrol.Slot);
            Assert.AreEqual(5, patrol.Sector);
            Assert.AreEqual("veil", patrol.Faction);
            Assert.AreEqual(HuntAlarmReason.Patrol, patrol.Reason);
            Assert.AreEqual(new ShipId(42), patrol.Patrol.Value);
            Assert.AreEqual("5", patrol.Facts["sector"]);
            Assert.AreEqual("veil", patrol.Facts["faction"]);
            Assert.AreEqual("patrol", patrol.Facts["reason"]);

            var clock = new AlarmRaised(1, "", HuntAlarmReason.SearchClock, null);
            Assert.AreEqual(HuntAlarmReason.SearchClock, clock.Reason);
            Assert.IsFalse(clock.Patrol.HasValue);
            Assert.AreEqual(string.Empty, clock.Facts["faction"]);
            Assert.AreEqual("search-clock", clock.Facts["reason"]);
            Assert.AreEqual("pick-closed", new AlarmRaised(1, "", HuntAlarmReason.PickClosed, null).Facts["reason"]);
        }

        [Test]
        public void AlarmRaised_UnmappedReason_ThrowsNamingTheReason()
        {
            var reason = (HuntAlarmReason)99;
            var thrown = Assert.Throws<ArgumentOutOfRangeException>(
                () => new AlarmRaised(1, "veil", reason, null));

            Assert.AreEqual("reason", thrown.ParamName);
            StringAssert.Contains(reason.ToString(), thrown.Message);
        }

        [Test]
        public void PatrolSilenced_CarriesTheSectorFactionAndPatrol()
        {
            var moment = new PatrolSilenced(5, "veil", new ShipId(42));

            Assert.AreEqual("patrol-silenced", PatrolSilenced.SilencedSlot);
            Assert.AreEqual(PatrolSilenced.SilencedSlot, moment.Slot);
            Assert.AreEqual(5, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual(new ShipId(42), moment.Patrol);
            Assert.AreEqual("5", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
        }

        [Test]
        public void EliteAnnounced_ConvertsTheSectorAndCarriesTheShip()
        {
            var moment = new EliteAnnounced(new EliteMoment(4, "veil", new ShipId(42)));

            Assert.AreEqual("elite-announced", EliteAnnounced.AnnouncedSlot);
            Assert.AreEqual(EliteAnnounced.AnnouncedSlot, moment.Slot);
            Assert.AreEqual(5, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual(new ShipId(42), moment.Ship);
            Assert.AreEqual("5", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
        }

        [Test]
        public void EliteBeaten_ConvertsTheSectorAndCarriesTheShip()
        {
            var moment = new EliteBeaten(new EliteMoment(4, "veil", new ShipId(42)));

            Assert.AreEqual("elite-beaten", EliteBeaten.BeatenSlot);
            Assert.AreEqual(EliteBeaten.BeatenSlot, moment.Slot);
            Assert.AreEqual(5, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual(new ShipId(42), moment.Ship);
            Assert.AreEqual("5", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
        }

        [Test]
        public void ShipEarned_ConvertsTheSectorAndNamesTheChassis()
        {
            var moment = new ShipEarned(new ShipUnlocked(4, "veil", "wasp", true));

            Assert.AreEqual("ship-unlocked", ShipEarned.EarnedSlot);
            Assert.AreEqual(ShipEarned.EarnedSlot, moment.Slot);
            Assert.AreEqual(5, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.AreEqual("wasp", moment.Chassis);
            Assert.IsTrue(moment.FirstOfAny);
            Assert.AreEqual("5", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
            Assert.AreEqual("wasp", moment.Facts["ship"]);
        }

        [Test]
        public void SectorEntered_CarriesItsFaction()
        {
            var named = new SectorEntered(2, "veil");
            Assert.AreEqual("veil", named.Faction);
            Assert.AreEqual("veil", named.Facts["faction"]);
            Assert.AreEqual("2", named.Facts["sector"]);

            var empty = new SectorEntered(1, "");
            Assert.AreEqual(string.Empty, empty.Faction);
            Assert.AreEqual(string.Empty, empty.Facts["faction"]);
        }

        [Test]
        public void CombatStarted_CarriesTheSectorAndFaction()
        {
            var moment = new CombatStarted(3, "veil", laterWave: false);

            Assert.AreEqual("combat-start", CombatStarted.StartedSlot);
            Assert.AreEqual(CombatStarted.StartedSlot, moment.Slot);
            Assert.AreEqual(3, moment.Sector);
            Assert.AreEqual("veil", moment.Faction);
            Assert.IsFalse(moment.LaterWave);
            Assert.AreEqual("3", moment.Facts["sector"]);
            Assert.AreEqual("veil", moment.Facts["faction"]);
            Assert.IsTrue(new CombatStarted(3, "veil", laterWave: true).LaterWave);

            var missingFaction = Assert.Throws<ArgumentNullException>(() => new CombatStarted(1, null, false));
            Assert.AreEqual("faction", missingFaction.ParamName);
        }

        [Test]
        public void SectorMoments_RejectsANullStreamFactionOrIntroductionTest_AndAllowsNeitherHuntNorElite()
        {
            var stream = new RunMomentStream();
            var missingStream = Assert.Throws<ArgumentNullException>(
                () => new SectorMoments(null, "", null, null, null, _ => false, false));
            Assert.AreEqual("moments", missingStream.ParamName);
            var missingFaction = Assert.Throws<ArgumentNullException>(
                () => new SectorMoments(stream, null, null, null, null, _ => false, false));
            Assert.AreEqual("faction", missingFaction.ParamName);
            var missingTest = Assert.Throws<ArgumentNullException>(
                () => new SectorMoments(stream, "", null, null, null, null, false));
            Assert.AreEqual("introduces", missingTest.ParamName);

            var wired = new SectorMoments(stream, "", null, null, null, _ => false, false);
            Assert.DoesNotThrow(wired.Dispose);
        }

        [Test]
        public void SectorMoments_FirstWave_RaisesCombatStartedOnce()
        {
            var stream = new RunMomentStream();
            var waves = new WaveSignal();
            var moments = new SectorMoments(stream, "veil", null, null, waves, _ => false, false);

            waves.Raise(2);

            Assert.AreEqual(1, stream.Moments.Count);
            var started = (CombatStarted)stream.Moments[0];
            Assert.AreEqual(3, started.Sector);
            Assert.AreEqual("veil", started.Faction);
            Assert.IsFalse(started.LaterWave);
            moments.Dispose();
        }

        [Test]
        public void SectorMoments_FirstWaveLedByANewRival_IntroducesItInsteadOfStartingCombat()
        {
            var stream = new RunMomentStream();
            var waves = new WaveSignal();
            var asked = 0;
            var moments = new SectorMoments(stream, "bastion", null, null, waves, _ => ++asked > 0, false);

            waves.Raise(1);
            waves.Raise(1);

            Assert.AreEqual(1, asked, "only the sector's first wave asks");
            Assert.AreEqual(2, stream.Moments.Count);
            var introduced = (RivalIntroduced)stream.Moments[0];
            Assert.AreEqual(RivalIntroduced.IntroducedSlot, introduced.Slot);
            Assert.AreEqual(2, introduced.Sector);
            Assert.AreEqual("bastion", introduced.Facts["faction"]);
            Assert.IsTrue(((CombatStarted)stream.Moments[1]).LaterWave);
            moments.Dispose();
        }

        [Test]
        public void SectorMoments_LaterWaves_RaiseCombatStartedMarkedLater()
        {
            var stream = new RunMomentStream();
            var waves = new WaveSignal();
            var moments = new SectorMoments(stream, "veil", null, null, waves, _ => false, false);

            waves.Raise(2);
            waves.Raise(2);
            waves.Raise(2);

            Assert.AreEqual(3, stream.Moments.Count);
            Assert.IsFalse(((CombatStarted)stream.Moments[0]).LaterWave);
            Assert.IsTrue(((CombatStarted)stream.Moments[1]).LaterWave);
            Assert.IsTrue(((CombatStarted)stream.Moments[2]).LaterWave);
            moments.Dispose();
        }

        [Test]
        public void SectorMoments_IntroducedRival_SpeaksCombatStartOnceTheFactionShipIsEarned()
        {
            var earnedStream = new RunMomentStream();
            var earnedWaves = new WaveSignal();
            var earned = new SectorMoments(earnedStream, "veil", null, null, earnedWaves, _ => true, true);
            earnedWaves.Raise(0);
            Assert.AreEqual(CombatStarted.StartedSlot, ((RivalIntroduced)earnedStream.Moments[0]).Slot);
            earned.Dispose();

            var freshStream = new RunMomentStream();
            var freshWaves = new WaveSignal();
            var fresh = new SectorMoments(freshStream, "veil", null, null, freshWaves, _ => true, false);
            freshWaves.Raise(0);
            Assert.AreEqual(RivalIntroduced.IntroducedSlot, ((RivalIntroduced)freshStream.Moments[0]).Slot);
            fresh.Dispose();
        }

        [Test]
        public void ShippedSheet_RivalIntroducedIsMustSay_AndEachFactionOpensWithACompanionWarning()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            Assert.IsTrue(sheet.Find(RivalIntroduced.IntroducedSlot).MustSay, "the introduction always speaks");

            var lines = sheet.LoadLines();
            foreach (var faction in new[] { "shoal", "veil", "bastion" })
            {
                var moment = new RivalIntroduced(1, faction, null, false);
                var picked = lines.Pick(moment.Slot, moment.Facts, _ => 0, withReply: false, _ => false);
                Assert.IsNotEmpty(picked, faction);
                Assert.AreEqual(LineTable.CompanionSpeaker, picked[0].Speaker, faction);
            }
        }

        [Test]
        public void SectorMoments_EachFallenRival_RaisesRivalFell()
        {
            var stream = new RunMomentStream();
            var waves = new WaveSignal();
            var moments = new SectorMoments(stream, "veil", null, null, waves, _ => false, false);

            waves.Fell(1);
            waves.Fell(1);

            Assert.AreEqual(2, stream.Moments.Count);
            var fell = (RivalFell)stream.Moments[1];
            Assert.AreEqual(RivalFell.FellSlot, fell.Slot);
            Assert.AreEqual(2, fell.Sector);
            Assert.AreEqual("veil", fell.Facts["faction"]);
            moments.Dispose();
        }

        [Test]
        public void ShippedSheet_RivalFellIsMustSay_AndEachFactionHasALine()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            Assert.IsTrue(sheet.Find(RivalFell.FellSlot).MustSay, "the fallen rival's line always plays");

            var lines = sheet.LoadLines();
            foreach (var faction in new[] { "shoal", "veil", "bastion" })
            {
                var moment = new RivalFell(1, faction);
                Assert.IsNotEmpty(lines.Pick(moment.Slot, moment.Facts, _ => 0, withReply: false, _ => false), faction);
            }
        }

        [TestCase(RepairCallReason.VisitComplete, "repair-visit-complete", "RP7a",
            "Hull's sound, pilot. You're clear to fly.")]
        [TestCase(RepairCallReason.WaveInterrupted, "repair-wave-interrupted", "RP8a",
            "Hostiles on scope. We're closing the cradle.")]
        [TestCase(RepairCallReason.WaveClosed, "repair-wave-closed", "RP9a",
            "Cradle's closed, pilot. We've still got hostiles out there.")]
        [TestCase(RepairCallReason.LastPlate, "repair-last-plate", "RP10a",
            "That was our last hull plate, pilot. You're patched as far as we can take you.")]
        [TestCase(RepairCallReason.ArrivedEmpty, "repair-arrived-empty", "RP11a",
            "We're out of plates, pilot. You'll have to try somewhere else.")]
        [TestCase(RepairCallReason.ReturnedEmpty, "repair-returned-empty", "RP12a",
            "Still dry, pilot. You took the last one.")]
        [TestCase(RepairCallReason.LingeringEmpty, "repair-lingering-empty", "RP13a",
            "Pilot, you can park there all day. We're still out of plates.")]
        public void RepairCrewCalled_SpeaksItsReasonsSlot_AndTheShippedSheetCarriesItsOneCrewLine(
            RepairCallReason reason, string slot, string id, string text)
        {
            var heardFor = -1f;
            var call = new RepairCall(reason, () => true, seconds => heardFor = seconds);
            var moment = new RepairCrewCalled(call, 2);
            Assert.AreEqual(slot, moment.Slot);
            Assert.AreEqual("2", moment.Facts["sector"]);
            moment.Heard(4.5f);
            Assert.AreEqual(4.5f, heardFor, "hearing the moment hears its call");

            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            Assert.AreEqual("Repair crew", sheet.Find(slot).SpokenBy);
            var picked = sheet.LoadLines().Pick(slot, moment.Facts, _ => 0, withReply: true, _ => false);
            Assert.AreEqual(1, picked.Count, "one opener and no reply");
            Assert.AreEqual(id, picked[0].Id);
            Assert.AreEqual("Repair crew", picked[0].Speaker);
            Assert.AreEqual(text, picked[0].Text);
        }

        [Test]
        public void RepairCrewCalled_PostEliteClosed_SpeaksItsSlot_AndTheShippedSheetCarriesBothCrewLines()
        {
            var call = new RepairCall(RepairCallReason.PostEliteClosed, () => true, _ => { });
            var moment = new RepairCrewCalled(call, 2);
            Assert.AreEqual("repair-post-elite-closed", moment.Slot);
            Assert.AreEqual("2", moment.Facts["sector"]);

            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            var slot = sheet.Find(moment.Slot);
            Assert.AreEqual("Repair crew", slot.SpokenBy);
            Assert.IsTrue(slot.MustSay);
            Assert.IsFalse(slot.OncePerRun);

            var lines = sheet.LoadLines();
            var first = lines.Pick(moment.Slot, moment.Facts, _ => 0, withReply: true, _ => false);
            var second = lines.Pick(moment.Slot, moment.Facts, _ => 1, withReply: true, _ => false);
            Assert.AreEqual(1, first.Count, "the pool picks one opener");
            Assert.AreEqual(1, second.Count, "the pool picks one opener");
            Assert.AreEqual("RP15a", first[0].Id);
            Assert.AreEqual("Repair crew", first[0].Speaker);
            Assert.AreEqual("Cradle's closed, pilot. Plates are packed away now, so head for the gate.", first[0].Text);
            Assert.AreEqual("RP15b", second[0].Id);
            Assert.AreEqual("Repair crew", second[0].Speaker);
            Assert.AreEqual("We're shutting the cradle down, pilot. The clamps are stowed and the crew is heading home.",
                second[0].Text);
        }

        [Test]
        public void SectorMoments_Disposed_IgnoresTheWaveSignal()
        {
            var stream = new RunMomentStream();
            var waves = new WaveSignal();
            var moments = new SectorMoments(stream, "veil", null, null, waves, _ => false, false);
            Assert.AreEqual(2, waves.SubscriberCount, "the bridge subscribed to both signals");

            moments.Dispose();
            waves.Raise(2);
            waves.Fell(2);

            Assert.AreEqual(0, stream.Moments.Count);
            Assert.AreEqual(0, waves.SubscriberCount);
        }

        [Test]
        public void ShippedSheet_HasAMustSayLineSlotForEveryMoment()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            Assert.IsTrue(sheet, "the line sheet ships");

            foreach (var moment in RunStarted.AllSlots.Append(PlayerDied.DeathSlot))
                Assert.IsTrue(sheet.Find(moment).MustSay, $"{moment} is must-say");
        }

        [Test]
        public void ShippedSheet_HasALineSlotForEveryInRunMoment()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);

            foreach (var moment in new[]
                     {
                         SectorEntered.SectorSlot, CacheClaimed.CacheSlot, ModPicked.PickSlot, ArmoryPicked.PickSlot,
                         CloseCall.CloseCallSlot, StationArrived.RepairSlot, StationArrived.RepairFullSlot,
                         StationArrived.RepairCriticalSlot, StationArrived.ModSlot, StationArrived.ArmorySlot,
                         PatrolSpotted.SpottedSlot, AlarmRaised.AlarmSlot,
                         PatrolSilenced.SilencedSlot, CombatStarted.StartedSlot, EliteAnnounced.AnnouncedSlot,
                         EliteBeaten.BeatenSlot, ShipEarned.EarnedSlot, RepairIntroduced.IntroSlot,
                     }.Concat(((RepairCallReason[])Enum.GetValues(typeof(RepairCallReason)))
                         .Select(RepairCrewCalled.SlotFor))
                     .Concat(((OpeningCue[])Enum.GetValues(typeof(OpeningCue))).Select(OpeningLine.SlotFor)))
                Assert.DoesNotThrow(() => sheet.Find(moment), $"{moment} has a line slot");
        }

        [Test]
        public void RepairIntroduced_SpeaksItsSlotWithTheSector_AndHearingItRecordsTheSave()
        {
            var heard = false;
            var due = true;
            var moment = new RepairIntroduced(2, () => due, () => heard = true);

            Assert.AreEqual("repair-intro", moment.Slot);
            CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["sector"] = "2" }, moment.Facts);
            Assert.IsTrue(moment.StillDue);
            due = false;
            Assert.IsFalse(moment.StillDue, "the moment lapses once the repair objective hides");
            moment.Heard(2f);
            Assert.IsTrue(heard, "hearing the line records the save's flag");
        }

        [Test]
        public void OpeningLine_MapsEachCue_AndHearingItRunsTheCallback()
        {
            var heard = false;
            var due = true;
            var moment = new OpeningLine(OpeningCue.Destination, () => due, () => heard = true);

            Assert.AreEqual("opening.destination", moment.Slot);
            Assert.IsEmpty(moment.Facts);
            Assert.IsTrue(moment.StillDue);
            moment.Heard(2f);
            Assert.IsTrue(heard, "hearing the line runs its callback");
            due = false;
            Assert.IsFalse(moment.StillDue, "a passed beat drops the line");
            Assert.Throws<ArgumentOutOfRangeException>(() => OpeningLine.SlotFor((OpeningCue)99));
        }

        [Test]
        public void ShippedSheet_OpeningSlotsMatchTheCues_AndEachLoadsALine()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            var lines = sheet.LoadLines();

            foreach (OpeningCue cue in Enum.GetValues(typeof(OpeningCue)))
            {
                var slot = sheet.Find(OpeningLine.SlotFor(cue));
                var scripted = cue is not (OpeningCue.WrongWay or OpeningCue.Dock);
                Assert.AreEqual(scripted, slot.MustSay, OpeningLine.SlotFor(cue));
                Assert.IsFalse(slot.OncePerRun, OpeningLine.SlotFor(cue));
                Assert.AreEqual(LineTable.CompanionSpeaker, slot.SpokenBy);
                Assert.IsNotEmpty(lines.Pick(slot.Moment, new Dictionary<string, string>(), _ => 0, false, _ => false),
                    "each opening slot has an In game line");
            }
        }

        [Test]
        public void ShippedSheet_HuntEliteAndUnlockSlotsAreNotMustSay()
        {
            var lines = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);

            foreach (var slot in new[]
                     {
                         PatrolSpotted.SpottedSlot, AlarmRaised.AlarmSlot, PatrolSilenced.SilencedSlot,
                         CombatStarted.StartedSlot, EliteAnnounced.AnnouncedSlot, EliteBeaten.BeatenSlot,
                         ShipEarned.EarnedSlot,
                     })
                Assert.IsFalse(lines.Find(slot).MustSay, $"{slot} is not must-say");
        }

        [Test]
        public void ShippedGameHost_ReferencesTheShippedSheetAndFeel()
        {
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPath);

            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath), host.companionLines);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<CompanionFeelProfile>(FeelPath), host.companionFeel);
            Assert.IsTrue(host.companionLines && host.companionFeel, "test premise: both assets load");
        }

        private sealed class WaveSignal : IWaveSignal
        {
            public event Action<int, Ship> WaveSent;
            public event Action<int> RivalFell;

            public void Raise(int sectorIndex) => WaveSent?.Invoke(sectorIndex, null);

            public void Fell(int sectorIndex) => RivalFell?.Invoke(sectorIndex);

            public int SubscriberCount => (WaveSent == null ? 0 : WaveSent.GetInvocationList().Length)
                + (RivalFell == null ? 0 : RivalFell.GetInvocationList().Length);
        }
    }
}
