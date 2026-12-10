using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Loot;
using NUnit.Framework;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Factions
{
    /// <summary>The shipped enemy roster's guardrails: every kit a faction or elite flies shows a HUD icon and cannot one-shot the lightest player hull, recipes order damage ahead of support and fill the largest run wave, and each run sector keeps its faction's signature weapons.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class EnemyRosterEditModeTests
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const string HotRoundsPath = "Assets/Settings/Weapons/Mods/HotRounds.asset";
        private const float LightestPlayerEhp = 97f;
        private const int MaxDisruptionPerRecipe = 2;

        [Test]
        public void EveryFactionKit_CannotOneShotTheLightestHull()
        {
            var factions = Assets<Faction>();
            Assert.That(factions.Length, Is.GreaterThanOrEqualTo(3), "test premise: the three trial factions");
            foreach (var faction in factions)
            {
                Assert.DoesNotThrow(faction.CheckWaves, faction.name);
                Assert.IsNotEmpty(faction.waves, $"{faction.name} authors its wave recipes");
                foreach (var (kit, owner) in Kits(faction))
                    AssertKit(kit, owner);
            }
        }

        [Test]
        public void EveryEliteKit_CannotOneShotTheLightestHull_AndHoldsNoHotRounds()
        {
            var hotRounds = AssetDatabase.LoadAssetAtPath<LullMod>(HotRoundsPath);
            Assert.IsTrue(hotRounds, HotRoundsPath);
            var profiles = Assets<EliteProfile>();
            Assert.That(profiles.Length, Is.GreaterThanOrEqualTo(3), "test premise: the three trial elites");
            foreach (var profile in profiles)
            {
                Assert.DoesNotThrow(profile.Validate, profile.name);
                AssertKit(profile.Primary, $"{profile.name}'s weapon");
                if (profile.Secondary) AssertKit(profile.Secondary, $"{profile.name}'s ordnance");
                CollectionAssert.DoesNotContain(profile.Mods, hotRounds, $"{profile.name} spikes with HotRounds");
            }
        }

        [Test]
        public void EveryRecipe_LeadsWithDamage_AndNeverFieldsMoreSupportThanDamage()
        {
            foreach (var faction in Assets<Faction>())
            foreach (var recipe in faction.waves)
            {
                var context = $"{faction.name} '{recipe.name}'";
                Assert.IsFalse(recipe.minions[0].kit.IsOrdnance, $"{context}: a one-minion wave is all support");
                var support = 0;
                for (var i = 0; i < recipe.minions.Length; i++)
                {
                    if (recipe.minions[i].kit.IsOrdnance) support++;
                    Assert.That(support, Is.LessThanOrEqualTo(i + 1 - support),
                        $"{context}: its first {i + 1} minions field more support than damage");
                }
                Assert.That(support, Is.LessThanOrEqualTo(MaxDisruptionPerRecipe), $"{context}: disruption minions");
            }
        }

        [Test]
        public void EachRecipe_FillsTheLargestWaveAnyRunSectorSends()
        {
            var deal = TrialDeal();
            var largest = deal.Max(dealt => MostMinions(dealt).Max());
            Assert.That(largest, Is.GreaterThan(0), "test premise: a run sector sends minions");
            foreach (var faction in deal.Select(dealt => dealt.Faction).Distinct())
            foreach (var recipe in faction.waves)
                Assert.That(recipe.minions.Length, Is.GreaterThanOrEqualTo(largest), $"{faction.name} '{recipe.name}'");
        }

        [Test]
        public void OnlyVeilFliesTheRailgun_AndOnlyShoalTheScattergun_ElitesIncluded()
        {
            foreach (var dealt in TrialDeal())
            {
                var faction = dealt.Faction;
                var director = dealt.Layout.Spawners.OfType<WaveDirector>().Single();
                using var serialized = new SerializedObject(director);
                var elite = (EliteProfile)serialized.FindProperty("eliteProfile").objectReferenceValue;
                Assert.IsTrue(elite, $"{dealt.Name} ends at an elite");

                var kits = Kits(faction).Select(pair => pair.kit).Append(elite.Primary).Append(elite.Secondary)
                    .Where(kit => kit).ToArray();
                if (faction.id != "veil")
                    Assert.That(kits.OfType<Railguns>(), Is.Empty, $"{dealt.Name} flies a Railgun");
                if (faction.id != "shoal")
                    Assert.That(kits.OfType<Scatterguns>(), Is.Empty, $"{dealt.Name} flies a Scattergun");
            }
        }

        [Test, Category("RequiresLfsPng")]
        public void EveryShippedEnemyKit_HasAHudIcon()
        {
            foreach (var (kit, owner) in Assets<Faction>().SelectMany(Kits))
            {
                Assert.IsTrue(kit, $"{owner} has no kit");
                Assert.IsTrue(kit.HudIcon, $"{owner}: {kit.name} has no HUD icon");
            }

            foreach (var profile in Assets<EliteProfile>())
            {
                Assert.IsTrue(profile.Primary, $"{profile.name} has no weapon");
                Assert.IsTrue(profile.Primary.HudIcon,
                    $"{profile.name}'s weapon: {profile.Primary.name} has no HUD icon");
                if (profile.Secondary)
                    Assert.IsTrue(profile.Secondary.HudIcon,
                        $"{profile.name}'s ordnance: {profile.Secondary.name} has no HUD icon");
            }
        }

        private static void AssertKit(WeaponComponent kit, string owner)
        {
            Assert.IsTrue(kit, $"{owner} has no kit");
            Assert.That(SingleHit(kit), Is.LessThan(LightestPlayerEhp), $"{owner}: {kit.name}'s single hit");
        }

        // A trigger pull's damage on one target: every bolt of a volley and every pellet of a spread lands together.
        private static float SingleHit(WeaponComponent weapon)
        {
            var lasers = weapon as Lasers;
            if (lasers) return lasers.Damage * (lasers.FirePattern == FirePattern.Volley ? 2f : 1f);
            var rippers = weapon as Rippers;
            if (rippers) return rippers.Damage;
            var scatterguns = weapon as Scatterguns;
            if (scatterguns) return scatterguns.Damage * scatterguns.Pellets;
            var cannons = weapon as Cannons;
            if (cannons) return cannons.Damage;
            var railguns = weapon as Railguns;
            if (railguns) return railguns.Damage;
            var missiles = weapon as Missiles;
            if (missiles) return missiles.Damage;
            var grenades = weapon as Grenades;
            if (grenades) return grenades.BlastDamage;
            if (weapon as IonMines) return 0f;
            if (weapon as Harpoons) return 0f;
            throw new InvalidOperationException($"No single-hit reading for {weapon.name} ({weapon.GetType().Name}).");
        }

        private static IEnumerable<(WeaponComponent kit, string owner)> Kits(Faction faction)
        {
            yield return (faction.signature.kit, $"{faction.name} rival baseline");
            yield return (faction.minion.kit, $"{faction.name} minion baseline");
            foreach (var recipe in faction.waves)
            {
                yield return (recipe.rival.kit, $"{faction.name} '{recipe.name}' rival");
                foreach (var entry in recipe.minions)
                    yield return (entry.kit, $"{faction.name} '{recipe.name}' minion");
            }
        }

        private static IEnumerable<int> MostMinions(DealtSector dealt)
        {
            var director = dealt.Layout.Spawners.OfType<WaveDirector>().Single();
            using var serialized = new SerializedObject(director);
            var phases = serialized.FindProperty("phases");
            return Enumerable.Range(0, phases.arraySize).Select(phases.GetArrayElementAtIndex)
                .Where(phase => phase.FindPropertyRelative(nameof(SectorPhase.sendsWaves)).boolValue)
                .Select(phase => phase.FindPropertyRelative(nameof(SectorPhase.mostMinions)).intValue)
                .ToArray();
        }

        private static DealtSector[] TrialDeal()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            Assert.IsTrue(run, $"Sector run missing at {RunPath}");
            return run.InOrder().ToArray();
        }

        private static T[] Assets<T>() where T : Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
    }
}
