using System;
using System.Collections.Generic;
using System.Linq;
using AI.Pilots;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Factions
{
    /// <summary>What every shipped faction, wave recipe and elite must satisfy, read from the live assets: fair single hits, waves that can hurt, weapons and unlocks of its own, and a complete authoring.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class EnemyRosterEditModeTests
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const string LoadoutPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const string HotRoundsPath = "Assets/Settings/Weapons/Mods/HotRounds.asset";

        [Test]
        public void NoEnemyWeapon_KillsTheLightestOfferedShipFromFullHealthInOneHit()
        {
            var offered = Load<ItemSubset>(LoadoutPath).ships.Select(ship => ship.ResolveStats()).ToArray();
            var lightestHull = offered.Min(stats => stats.maxHealth);
            var lightestPool = offered.Min(stats => stats.maxHealth + stats.maxShield);

            foreach (var (kit, owner, damageFactor) in FactionKits().Concat(EliteKits()))
            {
                // A missile's direct hit goes past the shield.
                var pool = kit as Missiles ? lightestHull : lightestPool;
                Assert.That(SingleHit(kit) * damageFactor, Is.LessThan(pool), $"{owner}: {kit.name}'s single hit");
            }
        }

        [Test]
        public void EveryElite_IsValid_AndCarriesNoHotRounds()
        {
            var hotRounds = Load<LullMod>(HotRoundsPath);
            foreach (var profile in Assets<EliteProfile>())
            {
                Assert.DoesNotThrow(profile.Validate, profile.name);
                CollectionAssert.DoesNotContain(profile.Mods, hotRounds, profile.name);
            }
        }

        [Test]
        public void EveryRecipe_LeadsWithDamage_AndNeverFieldsMoreSupportThanDamage()
        {
            foreach (var faction in Assets<Faction>())
            foreach (var recipe in faction.waves)
            {
                var support = 0;
                for (var i = 0; i < recipe.minions.Length; i++)
                {
                    if (recipe.minions[i].kit.IsOrdnance) support++;
                    Assert.That(support * 2, Is.LessThanOrEqualTo(i + 1),
                        $"{faction.name} '{recipe.name}': support among its first {i + 1} minions");
                }
            }
        }

        [Test]
        public void NoTwoRunFactions_FlyTheSameWeapon_ElitesIncluded()
        {
            var flownBy = new Dictionary<WeaponComponent, Faction>();
            foreach (var sector in RunSectors())
            {
                var elite = Elite(sector);
                foreach (var kit in Kits(sector.Faction).Append(elite.Primary).Append(elite.Secondary).Where(kit => kit))
                {
                    flownBy.TryAdd(kit, sector.Faction);
                    Assert.AreSame(flownBy[kit], sector.Faction, kit.name);
                }
            }
        }

        [Test]
        public void EveryRunFaction_IsComplete_AndItsOwn()
        {
            var factions = RunSectors().Select(sector => sector.Faction).ToArray();
            Assert.IsNotEmpty(factions);
            CollectionAssert.AllItemsAreUnique(factions.Select(faction => faction.id));
            CollectionAssert.AllItemsAreUnique(factions.Select(faction => faction.Unlocks));
            CollectionAssert.IsSubsetOf(factions.Select(faction => faction.Unlocks), Load<ItemSubset>(LoadoutPath).ships);

            foreach (var faction in factions)
            {
                Assert.IsNotEmpty(faction.waves, faction.name);
                Assert.DoesNotThrow(faction.CheckWaves, faction.name);
                Assert.DoesNotThrow(faction.CheckPalettes, faction.name);
                Assert.DoesNotThrow(() => _ = faction.ElitePilot, faction.name);
                Assert.DoesNotThrow(() => _ = faction.EliteName, faction.name);
                AssertPaintsWholeHull(faction.Rival.ship, faction.Rival.hull, $"{faction.name} rival");
                AssertPaintsWholeHull(faction.Minion.ship, faction.Minion.hull, $"{faction.name} minion");
                AssertPaintsWholeHull(faction.EliteShip, faction.elite.hull, $"{faction.name} elite");
            }
        }

        [Test]
        public void EveryRunFaction_OnlyRivalsAndElitesRushLockouts()
        {
            foreach (var sector in RunSectors())
            {
                var faction = sector.Faction;
                Assert.IsTrue(faction.Rival.pilot.GetComponent<Pilot>().AuthoredTemper.rushesLockout,
                    $"{faction.name} rival rushes");
                Assert.IsTrue(faction.ElitePilot.GetComponent<Pilot>().AuthoredTemper.rushesLockout,
                    $"{faction.name} elite rushes");
                Assert.IsFalse(faction.Minion.pilot.GetComponent<Pilot>().AuthoredTemper.rushesLockout,
                    $"{faction.name} minion holds its usual ring");
            }
        }

        [Test]
        public void EveryRunSector_SendsAWave()
        {
            foreach (var sector in RunSectors())
            {
                using var director = new SerializedObject(Director(sector));
                var phases = director.FindProperty("phases");
                Assert.IsTrue(Enumerable.Range(0, phases.arraySize).Any(i => phases.GetArrayElementAtIndex(i)
                    .FindPropertyRelative(nameof(SectorPhase.sendsWaves)).boolValue), sector.name);
            }
        }

        [Test, Category("RequiresLfsPng")]
        public void EveryEnemyWeapon_HasAHudIcon()
        {
            foreach (var (kit, owner, _) in FactionKits().Concat(EliteKits()))
                Assert.IsTrue(kit.HudIcon, $"{owner}: {kit.name}");
        }

        private static void AssertPaintsWholeHull(Ship chassis, Material[] hull, string rank)
        {
            if (hull == null || hull.Length == 0) return;
            Assert.AreEqual(chassis.VisualRig.Silhouette.Sum(surface => surface.sharedMaterials.Length), hull.Length,
                $"{rank}: hull materials for '{chassis.name}'");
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

        private static IEnumerable<(WeaponComponent kit, string owner, float damageFactor)> FactionKits() =>
            Assets<Faction>().SelectMany(faction => Kits(faction).Select(kit => (kit, faction.name, 1f)));

        private static IEnumerable<(WeaponComponent kit, string owner, float damageFactor)> EliteKits()
        {
            foreach (var profile in Assets<EliteProfile>())
            {
                var mods = new LullModStack();
                foreach (var mod in profile.Mods) mods.Add(mod);
                foreach (var step in profile.Escalation)
                foreach (var mod in step.fireMods) mods.Add(mod);

                foreach (var kit in new[] { profile.Primary, profile.Secondary })
                    if (kit) yield return (kit, profile.name, mods.For(kit, kit).Factor(WeaponModField.Damage));
            }
        }

        private static IEnumerable<WeaponComponent> Kits(Faction faction) =>
            faction.waves.SelectMany(recipe => recipe.minions.Select(entry => entry.kit).Append(recipe.rival.kit))
                .Append(faction.Rival.kit).Append(faction.Minion.kit);

        private static Sector[] RunSectors() => Load<SectorRun>(RunPath).Sectors.ToArray();

        private static WaveDirector Director(Sector sector) => sector.Spawners.OfType<WaveDirector>().Single();

        private static EliteProfile Elite(Sector sector)
        {
            using var director = new SerializedObject(Director(sector));
            var elite = director.FindProperty("eliteProfile").objectReferenceValue as EliteProfile;
            Assert.IsTrue(elite, $"{sector.name} ends at an elite");
            return elite;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsTrue(asset, path);
            return asset;
        }

        private static T[] Assets<T>() where T : Object
        {
            var found = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
            Assert.IsNotEmpty(found, typeof(T).Name);
            return found;
        }
    }
}
