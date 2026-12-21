using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Mods;
using Damage;
using Game.Companion;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Moments.Finds;
using Game.Runs;
using NUnit.Framework;
using Ships.Registry;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Companion
{
    /// <summary>
    /// The contract between the moments the game raises and the shipped line sheet. Slots and facts are read off
    /// real moments, and a moment type without a sample here fails, so a new one cannot skip the rule.
    /// </summary>
    [Category("UI")]
    public sealed class CompanionLineRuleEditModeTests
    {
        private const string SheetPath = "Assets/Settings/Game/Companion/CompanionLines.asset";

        private CompanionLineSheet sheet;
        private LineTable lines;
        private string[] factions;
        private WeaponComponent weapon;
        private WeaponMod mod;

        [SetUp]
        public void SetUp()
        {
            sheet = AssetDatabase.LoadAssetAtPath<CompanionLineSheet>(SheetPath);
            lines = sheet.LoadLines();
            factions = Assets<Faction>("t:Faction").Select(faction => faction.id).ToArray();
            weapon = Assets<GameObject>("t:Prefab", "Assets/Prefabs/Weapons")
                .Select(prefab => prefab.GetComponent<WeaponComponent>()).First(found => found);
            mod = ScriptableObject.CreateInstance<WeaponMod>();
            mod.Configure("Overclock", WeaponModField.Damage, 0.25f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(mod);

        [Test]
        public void EveryMomentTheGameRaises_HasALineSlot()
        {
            var moments = Moments(factions[0]).ToList();
            var raisable = TypeCache.GetTypesDerivedFrom<IRunMoment>()
                .Where(type => type.Assembly == typeof(IRunMoment).Assembly && !type.IsAbstract);
            Assert.That(raisable.Except(moments.Select(moment => moment.GetType())), Is.Empty,
                "these moments need a sample in Moments()");

            var raised = moments.Select(moment => moment.Slot).Union(RunStarted.AllSlots);
            Assert.That(raised.Except(sheet.Slots.Select(slot => slot.Moment)), Is.Empty,
                "raising a moment whose line slot is missing throws mid-run");
        }

        [Test]
        public void EveryLine_QuotesOnlyFactsItsMomentSupplies()
        {
            var broken = new HashSet<string>();
            foreach (var moment in factions.SelectMany(Moments))
            foreach (var line in SpeakableLines(moment))
            {
                var text = line.Text;
                foreach (var fact in moment.Facts)
                    if (fact.Value.Length > 0)
                        text = text.Replace("{" + fact.Key + "}", fact.Value);
                if (text.IndexOfAny(new[] { '{', '}' }) >= 0) broken.Add($"{line.Id}: {text}");
            }

            Assert.That(broken, Is.Empty);
        }

        [Test]
        public void AMomentWithWrittenLines_SpeaksForEveryFaction()
        {
            var silent = new HashSet<string>();
            foreach (var faction in factions)
            foreach (var moment in Moments(faction))
            {
                var written = factions.Any(other => Speaks(moment.Slot,
                    new Dictionary<string, string> { ["faction"] = other }));
                if (written && !Speaks(moment.Slot, moment.Facts)) silent.Add($"{moment.Slot} for {faction}");
            }

            Assert.That(silent, Is.Empty);
        }

        private IEnumerable<IRunMoment> Moments(string faction)
        {
            yield return new HangarOpened();
            yield return new RunStarted(PastRuns.FromRuns(null));
            yield return After((RunRecord.Died, 1));
            yield return After((RunRecord.Died, 2), (RunRecord.Died, 1));
            yield return After((RunRecord.Extracted, 2), (RunRecord.Extracted, 1));
            yield return new SectorEntered(1, faction);
            yield return new PlayerDied(1, DamageKind.Laser, faction);
            yield return new CloseCall(1, .1f);
            foreach (var cue in Values<OpeningCue>()) yield return new OpeningLine(cue, () => true, () => { });

            yield return new PatrolSpotted(1, faction, new ShipId(1));
            yield return new PatrolSilenced(1, faction, new ShipId(1));
            foreach (var reason in Values<HuntAlarmReason>()) yield return new AlarmRaised(1, faction, reason, null);
            yield return new CombatStarted(1, faction, laterWave: false);
            yield return new RivalIntroduced(1, faction, null, factionShipEarned: false);
            yield return new RivalFell(1, faction);
            yield return new EliteAnnounced(new EliteMoment(0, faction, new ShipId(1)));
            yield return new EliteBeaten(new EliteMoment(0, faction, new ShipId(1)));
            yield return new ShipEarned(new ShipUnlocked(0, faction, "Ship", true));

            yield return new ArmoryPicked(1, weapon);
            yield return new ModPicked(mod);
            yield return new CacheClaimed(1, "hull");
            yield return new RepairIntroduced(1, () => true, () => { });
            foreach (var reason in Values<RepairCallReason>())
                yield return new RepairCrewCalled(new RepairCall(reason, () => true, _ => { }), 1);
            foreach (var kind in Values<StationKind>())
            foreach (var hull in new[] { 0f, StationArrived.RepairCriticalBelow, 1f })
                yield return StationArrived.On(kind, 1, hull);
        }

        private static RunStarted After(params (string outcome, int sectors)[] runs) =>
            new RunStarted(PastRuns.FromRuns(runs.Select(run => (
                new RunRecord
                {
                    outcome = run.outcome,
                    sectorsCleared = run.sectors,
                    killingBlow = new KillingBlowRow { kind = nameof(DamageKind.Laser) }
                },
                new Scoreboard.Row(run.sectors, 0, 0f, default))).ToList()));

        // Steps both of the table's random picks, so every opener and reply comes up.
        private IEnumerable<SpokenLine> SpeakableLines(IRunMoment moment)
        {
            for (int opener = 0, openers = 1; opener < openers; opener++)
            for (int reply = 0, replies = 1; reply < replies; reply++)
            {
                int openerRow = opener, replyRow = reply, picks = 0;
                foreach (var line in lines.Pick(moment.Slot, moment.Facts, count =>
                         {
                             if (picks++ == 0)
                             {
                                 openers = count;
                                 return openerRow;
                             }

                             replies = count;
                             return replyRow;
                         }, true, _ => false))
                    yield return line;
            }
        }

        private bool Speaks(string slot, IReadOnlyDictionary<string, string> facts) =>
            lines.Pick(slot, facts, _ => 0, false, _ => false).Count > 0;

        private static IEnumerable<T> Values<T>() => Enum.GetValues(typeof(T)).Cast<T>();

        private static IEnumerable<T> Assets<T>(string filter, params string[] folders) where T : Object =>
            AssetDatabase.FindAssets(filter, folders.Length == 0 ? null : folders)
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)));
    }
}
