using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Balance;
using Combat.Weapons.Conditions;
using Game;
using Game.Preview;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Weapons;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.EditMode
{
    /// <summary>The loadout stat hash and the stat fingerprint over the authored assets: a hull's prefab asset and its instance hash alike, only marked fields move a hash, every balance field a run draws on is marked or listed, and list order does not count. Every edit lands on a scratch copy, never on an asset.</summary>
    [TestFixture]
    [Category("Ships")]
    public class StatHashEditModeTests
    {
        private const string HangarOfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const string LullModsPath = "Assets/Settings/Weapons/Mods/LullMods.asset";
        private const float MinionKillHeal = 10f;
        private const float RivalKillHeal = 40f;
        private const float PhaseWaveEvery = 6f;

        // Placement, teams, knockback weight, beacon/effect pacing, limp threshold, and references hashed where they fly.
        private static readonly string[] Unhashed =
        {
            "AIFlight.limpBelowHull",
            "ConcussionWave.waveMass",
            "Faction.unlocks",
            "FindStation.clearRadius", "FindStation.distanceMax", "FindStation.distanceMin",
            "FindStation.placementAttempts", "FindStation.spacing",
            "GuardDash.riposteShot",
            "ItemSubset.starter",
            "LockOnSensor.weapon",
            "PhaseSpineModule.beaconDistance", "PhaseSpineModule.beaconGraceSeconds", "PhaseSpineModule.beaconWarningSeconds",
            "PhaseSpineModule.placementAttempts", "PhaseSpineModule.zoneClearance", "PhaseSpineModule.zoneDistance",
            "ProjectileBase.mass",
            "Railguns.impactMass", "Railguns.impactSpeed",
            "SectorHunt.clearanceRadius", "SectorHunt.placementAttempts", "SectorHunt.spawnDistanceMax",
            "SectorHunt.spawnDistanceMin", "SectorHunt.team",
            "Ship.teamNumber", "Ship.wingtipScrapeEffectInterval",
            "WaveDirector.ambushSpawnAhead", "WaveDirector.backlineDepth", "WaveDirector.clearanceRadius",
            "WaveDirector.flankSpread", "WaveDirector.groupSpread", "WaveDirector.placementAttempts",
            "WaveDirector.spawnRadius", "WaveDirector.team",
        };

        private readonly List<Object> scratch = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var copy in scratch)
                if (copy) Object.DestroyImmediate(copy);
            scratch.Clear();
        }

        [Test]
        public void OfLoadout_PrefabAssetAndInstance_HashAlike_ForEveryHangarHull()
        {
            var hulls = HangarOffer().ships;
            foreach (var hull in hulls)
            {
                Assert.IsTrue(hull.Weapons, $"{hull.name}: the prefab asset has no weapons controller wired.");
                Assert.AreSame(hull.GetComponent<WeaponsController>(), hull.Weapons,
                    $"{hull.name}: the wired weapons controller must be the hull's own.");

                var assetLines = StatHash.Lines(hull);
                Assert.That(assetLines, Has.Some.StartsWith($"{hull.Weapons.PrimaryMountPrefab.name}/"),
                    $"{hull.name}: the prefab asset's lines must reach its primary mount's weapon.");

                var instance = Scratch(hull);
                CollectionAssert.AreEqual(assetLines, StatHash.Lines(instance), $"{hull.name}: asset and instance lines");
                Assert.AreEqual(StatHash.OfLoadout(hull), StatHash.OfLoadout(instance), $"{hull.name}: asset and instance hash");
            }

            Assert.AreEqual(hulls.Length, hulls.Select(StatHash.OfLoadout).Distinct().Count(),
                "Different hulls must not share a loadout stat hash.");
        }

        [Test]
        public void EveryBalanceFieldARunDrawsOn_IsMarkedStat_OrListedAsUnhashed()
        {
            var reached = new HashSet<Object>();
            var unmarked = new SortedSet<string>(StringComparer.Ordinal);
            Walk(HangarOffer(), reached, unmarked);
            Walk(AssetDatabase.LoadAssetAtPath<LullModPool>(LullModsPath), reached, unmarked);
            foreach (var sector in AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath).Sectors)
                Walk(sector, reached, unmarked);

            Assert.That(reached.OfType<WaveDirector>(), Is.Not.Empty, "test premise: the walk reaches the sectors' parts");
            Assert.That(reached.OfType<Cooldown>(), Is.Not.Empty, "test premise: the walk reaches the weapons' conditions");
            Assert.That(unmarked.Except(Unhashed), Is.Empty,
                "Two different runs would share a fingerprint: mark the field [Stat], or list it as unhashed.");
        }

        private static void Walk(object source, HashSet<Object> reached, SortedSet<string> unmarked)
        {
            if (source is Object item && !reached.Add(item)) return;
            foreach (var field in SerializedFields(source.GetType()))
            {
                var value = field.GetValue(source);
                var isStat = field.IsDefined(typeof(StatAttribute), false);
                foreach (var entry in value is IList list ? list.Cast<object>() : new[] { value })
                {
                    if (entry == null || entry is Object reference && !reference) continue;
                    if (!isStat && IsBalance(field, entry)) unmarked.Add($"{field.DeclaringType.Name}.{field.Name}");
                    if (isStat && !IsNumber(entry) && entry is not bool) Walk(entry, reached, unmarked);
                }
            }
        }

        private static bool IsNumber(object value) => value is float || value is int || value is Enum;

        // A lone mod reference is a key; a sector's parts are listed on the sector.
        private static bool IsBalance(FieldInfo field, object value) =>
            IsNumber(value) || value is Flight
            || !typeof(BehaviourMod).IsAssignableFrom(field.FieldType) && value is not SectorModule && value is not SectorSpawner
                && SerializedFields(value.GetType()).Any(inner => inner.IsDefined(typeof(StatAttribute), false));

        private static IEnumerable<FieldInfo> SerializedFields(Type type)
        {
            for (; type != null; type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsInitOnly && !field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField), false)))
                        yield return field;
        }

        [Test]
        public void OfLoadout_MovesWithMarkedFields_AndIgnoresUnmarkedOnes()
        {
            var ship = Scratch(HangarOffer().ships[0]);
            var weapon = Scratch(ship.Weapons.PrimaryMountPrefab);
            var baseline = StatHash.OfLoadout(ship);

            ship.Weapons.primaryMount = weapon;
            Assert.AreEqual(baseline, StatHash.OfLoadout(ship), "A copy with the same name and numbers is the same part.");

            ship.teamNumber += 1;
            SetSerialized(weapon, "displayName", property => property.stringValue += " (scratch)");
            Assert.AreEqual(baseline, StatHash.OfLoadout(ship), "Unmarked fields (team, display name) must not move the hash.");

            ship.maxHealth += 1f;
            var hullChanged = StatHash.OfLoadout(ship);
            Assert.AreNotEqual(baseline, hullChanged, "A marked hull number must move the hash.");

            var engine = StatHash.Of(ship.Engine);
            SetSerialized(weapon.GetComponent<Cooldown>(), "fireRate", property => property.floatValue += 0.01f);
            Assert.AreNotEqual(hullChanged, StatHash.OfLoadout(ship),
                "A marked number on a condition, two references from the hull, must move the hash.");
            Assert.AreEqual(engine, StatHash.Of(ship.Engine), "A weapon edit leaves the engine's hash alone.");
        }

        [Test]
        public void OfSetting_IgnoresListOrder()
        {
            var offer = HangarOffer();
            var baseline = StatHash.OfSetting(offer, null, new[] { ScratchSector(PhaseWaveEvery) }, MinionKillHeal, RivalKillHeal);

            var reordered = Object.Instantiate(offer);
            scratch.Add(reordered);
            Array.Reverse(reordered.ships);
            Array.Reverse(reordered.weapons);

            Assert.AreEqual(baseline,
                StatHash.OfSetting(reordered, null, new[] { ScratchSector(PhaseWaveEvery) }, MinionKillHeal, RivalKillHeal));
        }

        [Test]
        public void OfSetting_MovesWithEverySectorsEncounterSettingsAndKillRefills()
        {
            var offer = HangarOffer();
            var sector = ScratchSector(PhaseWaveEvery);
            var baseline = StatHash.OfSetting(offer, null, new[] { sector }, MinionKillHeal, RivalKillHeal);

            Assert.AreNotEqual(baseline,
                StatHash.OfSetting(offer, null, new[] { ScratchSector(PhaseWaveEvery + 1f) }, MinionKillHeal, RivalKillHeal),
                "A wave number on the sector must move the fingerprint.");
            var capped = ScratchSector(PhaseWaveEvery);
            SetSerialized(Director(capped), "minionCap", property => property.intValue++);
            Assert.AreNotEqual(baseline, StatHash.OfSetting(offer, null, new[] { capped }, MinionKillHeal, RivalKillHeal),
                "The minion cap must move the fingerprint.");
            var rivalCapped = ScratchSector(PhaseWaveEvery);
            SetSerialized(Director(rivalCapped), "rivalCap", property => property.intValue++);
            Assert.AreNotEqual(baseline, StatHash.OfSetting(offer, null, new[] { rivalCapped }, MinionKillHeal, RivalKillHeal),
                "The rival cap must move the fingerprint.");
            Assert.AreNotEqual(baseline,
                StatHash.OfSetting(offer, null, new[] { sector }, MinionKillHeal + 1f, RivalKillHeal),
                "The minion kill refill must move the fingerprint.");
            Assert.AreNotEqual(baseline,
                StatHash.OfSetting(offer, null, new[] { sector }, MinionKillHeal, RivalKillHeal + 1f),
                "The rival kill refill must move the fingerprint.");
            Assert.AreNotEqual(baseline,
                StatHash.OfSetting(offer, null, new[] { sector, ScratchSector(PhaseWaveEvery + 1f) }, MinionKillHeal, RivalKillHeal),
                "A later sector's waves must move the fingerprint.");
        }

        [Test]
        public void SettingHash_FirstFactionOverrideUsesTheOrderFlown()
        {
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            var run = host.sessionProfile.run;
            var random = new System.Random(7);
            var stock = host.SettingHash(run.InOrder());
            var fixedRun = SectorRun.Create(run.Sectors.ToArray());
            scratch.Add(fixedRun);

            Assert.AreEqual(stock, host.SettingHash(fixedRun.Deal(random)));
            Assert.AreNotEqual(stock, host.SettingHash(fixedRun.Deal(random, "veil")));
            Assert.AreNotEqual(stock, host.SettingHash(run.Deal(random, "veil")));
        }

        [Test]
        public void OfSetting_MovesWhenSectorsOrTheirPhasesReorderOrRepeat()
        {
            var offer = HangarOffer();
            var easy = ScratchSector(PhaseWaveEvery);
            var hard = ScratchSector(PhaseWaveEvery - 2f);

            var baseline = StatHash.OfSetting(offer, null, new[] { easy, hard }, MinionKillHeal, RivalKillHeal);

            Assert.AreNotEqual(baseline, StatHash.OfSetting(offer, null, new[] { hard, easy }, MinionKillHeal, RivalKillHeal),
                "Sector order sets the difficulty curve, so a reordered run must move the fingerprint.");
            Assert.AreNotEqual(baseline, StatHash.OfSetting(offer, null, new[] { easy, hard, hard }, MinionKillHeal, RivalKillHeal),
                "A repeated sector lengthens the run, so it must move the fingerprint.");

            var early = Phase(PhaseWaveEvery);
            var late = Phase(PhaseWaveEvery - 2f);
            string Phased(params SectorPhase[] phases)
            {
                var sector = ScratchSector(PhaseWaveEvery);
                SetPhases(sector, phases);
                return StatHash.OfSetting(offer, null, new[] { sector }, MinionKillHeal, RivalKillHeal);
            }
            Assert.AreNotEqual(Phased(early, late), Phased(late, early), "Phase order is pacing.");
            Assert.AreNotEqual(Phased(early, late), Phased(early, early, late), "A repeated phase lengthens the sector.");
        }

        [Test]
        public void OfSetting_AStagedDeal_HashesTheLayoutFlownAndItsPosition()
        {
            var offer = HangarOffer();
            var shipped = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath).Sectors;
            var sector = Scratch(shipped[0]);
            string Flown(int position) =>
                StatHash.OfSetting(offer, null, new[] { SectorRun.Stage(sector, position, shipped[0].Locales[0]) }, MinionKillHeal, RivalKillHeal);

            var baseline = Flown(0);
            Assert.AreNotEqual(baseline, Flown(2), "the flown position is in the fingerprint");
            SetSerialized(sector.Spawners.OfType<Substrate.Sectors.Elements.Hunt.SectorHunt>().Single(), "patrols",
                property => property.intValue += 5);
            var paced = Flown(0);
            Assert.AreNotEqual(baseline, paced, "the flown layout's hunt is in the fingerprint");
            sector.SetIdentity(shipped[1].Faction, sector.StationDress);
            Assert.AreNotEqual(paced, Flown(0), "the flown faction is in the fingerprint");
        }

        [Test]
        public void OfLoadout_DoesNotDependOnTheMachinesCulture()
        {
            var hull = HangarOffer().ships[0];
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                var expected = StatHash.OfLoadout(hull);

                // German writes 0.5 as "0,5".
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.AreEqual(expected, StatHash.OfLoadout(hull));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        private static ItemSubset HangarOffer()
        {
            var offer = AssetDatabase.LoadAssetAtPath<ItemSubset>(HangarOfferPath);
            Assert.IsNotNull(offer, $"Hangar offer missing at {HangarOfferPath}");
            return offer;
        }

        private T Scratch<T>(T original) where T : Component
        {
            var copy = Object.Instantiate(original);
            scratch.Add(copy.gameObject);
            return copy;
        }

        private static WaveDirector Director(Sector sector) => sector.Spawners.OfType<WaveDirector>().Single();

        // A copy of the shipped first sector whose wave director flies one phase.
        private Sector ScratchSector(float waveEvery)
        {
            var sector = Scratch(AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath).Sectors[0]);
            sector.name = "ScratchSector";
            SetPhases(sector, Phase(waveEvery));
            return sector;
        }

        private static SectorPhase Phase(float waveEvery) => new()
        {
            seconds = 40f, waveEvery = waveEvery, sendsWaves = true, fewestMinions = 1, mostMinions = 2,
        };

        private static void SetPhases(Sector sector, params SectorPhase[] phases) =>
            SetSerialized(Director(sector), "phases", property =>
            {
                property.arraySize = phases.Length;
                for (var i = 0; i < phases.Length; i++)
                    property.GetArrayElementAtIndex(i).boxedValue = phases[i];
            });

        private static void SetSerialized(Object target, string property, Action<SerializedProperty> edit)
        {
            var serialized = new SerializedObject(target);
            edit(serialized.FindProperty(property));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
