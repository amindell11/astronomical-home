using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Sectors;
using Game.Preview.Fixtures;
using NUnit.Framework;
using Combat.Weapons;
using Ships;
using Ships.Command;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using Tests.EditMode.Sectors;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorPagesEditModeTests
    {
        private readonly List<Object> trash = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [Test]
        public void List_HoldsTheRunSectors_ThenTheFixtures()
        {
            var run = ScratchDeals.ShippedRun();
            var fixtures = new[]
            {
                new PreviewFixture { layout = Layout("Boss") },
                new PreviewFixture { layout = Layout("Arena") },
            };
            var pages = new SectorPages(run, fixtures, Array.Empty<Sector>());
            Assert.That(pages.List.Select(page => page.Name).ToArray(), Is.EqualTo(new[]
            {
                "ShoalSector", "BastionSector", "VeilSector", "Boss", "Arena",
            }));
            Assert.That(pages.List.Select(page => page.Kind).Distinct(), Is.EqualTo(new[]
            {
                SectorPages.PageKind.RunSector, SectorPages.PageKind.Fixture,
            }));
        }

        [Test]
        public void UsedBy_NamesTheSectorsAndFixturesThatReferenceAValue()
        {
            var run = ScratchDeals.ShippedRun();
            var shoal = run.Sectors[0];
            var boss = Layout("Boss");
            boss.SetIdentity(shoal.Faction);
            var arena = Layout("Arena");
            arena.SetIdentity(run.Sectors[1].Faction);
            var fixtures = new[]
            {
                new PreviewFixture { layout = boss, locale = shoal.Locales[0] },
                new PreviewFixture { layout = arena, locale = shoal.Locales[0] },
            };
            var pages = new SectorPages(run, fixtures, Array.Empty<Sector>());

            var faction = pages.Uses(pages.List[0]).Single(value => value.Target == shoal.Faction);
            Assert.AreEqual("ShoalSector, Boss", faction.UsedBy);
        }

        [Test]
        public void Checks_ABadPart_ReturnsTheMessageItsStagingThrows_OnTheSectorsPage()
        {
            var sector = ScratchDeals.RunSector(trash, "BadSector");
            using (var director = new SerializedObject(sector.Spawners.OfType<WaveDirector>().Single()))
            {
                var phase = director.FindProperty("phases").GetArrayElementAtIndex(0);
                phase.FindPropertyRelative(nameof(SectorPhase.fewestMinions)).intValue = 2;
                phase.FindPropertyRelative(nameof(SectorPhase.mostMinions)).intValue = 0;
                director.ApplyModifiedPropertiesWithoutUndo();
            }
            var run = Track(SectorRun.Create(sector));
            var thrown = Assert.Throws<InvalidOperationException>(() => SectorRun.Stage(sector, 0, sector.Locales[0]));
            StringAssert.Contains(thrown.Message, Assert.Throws<InvalidOperationException>(() => run.InOrder()).Message,
                "the headless deal refuses the run with the same reason");
            var pages = new SectorPages(run, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());

            Assert.That(pages.Checks(pages.List.Single(page => page.Name == "BadSector")),
                Is.EqualTo(new[] { $"At position 1: {thrown.Message}" }));
        }

        [TestCase("more", "a run holds at most 3")]
        [TestCase("twice", "lists sector 'SectorA' twice")]
        [TestCase("shared locale", "a locale belongs to one sector")]
        public void Checks_AMalformedRun_ShowsTheRunsOwnFailure_OnEverySectorPage(string fault, string reason)
        {
            var a = ScratchDeals.RunSector(trash, "SectorA");
            var run = Track(fault switch
            {
                "more" => SectorRun.Create(a, ScratchDeals.RunSector(trash, "SectorB"), ScratchDeals.RunSector(trash, "SectorC"),
                    ScratchDeals.RunSector(trash, "SectorD")),
                "twice" => SectorRun.Create(a, a),
                _ => SectorRun.Create(a, ScratchDeals.RunSector(trash, "SectorB")),
            });
            var failure = Assert.Throws<InvalidOperationException>(() => run.Check()).Message;
            StringAssert.Contains(reason, failure);

            var pages = new SectorPages(run, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());

            foreach (var page in pages.List)
            {
                Assert.That(pages.Checks(page), Is.EqualTo(new[] { failure }), page.Name);
                Assert.DoesNotThrow(() => pages.Uses(page), page.Name);
            }
        }

        [TestCase("ShoalSector", "rivalCap", "TrialSector")]
        [TestCase("ShoalSector", "patrols", "TrialSector")]
        [TestCase("ShoalSector", "leadsAhead", "ShoalSector")]
        [TestCase("ShoalSector", "holdsForModPick", "ShoalSector")]
        [TestCase("BastionSector", "holdsForModPick", "TrialSector")]
        [TestCase("BastionSector", "rivalCap", "TrialSector")]
        [TestCase("BastionSector", "patrols", "BastionSector")]
        [TestCase("BastionSector", "phases", "BastionSector")]
        [TestCase("VeilSector", "rivalCap", "VeilSector")]
        [TestCase("VeilSector", "modStations", "TrialSector")]
        public void Encounter_NamesTheVariantThatOverridesAValue_ElseTrialSector(string sector, string field, string authoredIn)
        {
            var layout = ScratchDeals.ShippedRun().Sectors.Single(candidate => candidate.name == sector);

            var found = SectorPages.Encounter(layout).Single(candidate => candidate.Field == field);

            Assert.AreEqual(authoredIn, found.AuthoredIn);
        }

        [Test]
        public void Encounter_ListsEveryPartsFields_ByNamesThePartsSerialize()
        {
            var fields = SectorPages.Encounter(ScratchDeals.ShippedRun().Sectors[0]);

            Assert.That(fields.Select(field => field.Field), Is.EqualTo(new[]
            {
                "phases", "rivalCap", "minionCap", "eliteProfile", "patrols", "searchSeconds", "holdsForModPick",
                "repairStations", "modStations", "leadsAhead", "armories", "preset",
            }));
            foreach (var field in fields)
            {
                using var serialized = new SerializedObject(field.Target);
                Assert.IsNotNull(serialized.FindProperty(field.Field), $"{field.Target.GetType().Name}.{field.Field}");
            }
        }

        [Test]
        public void RankPilots_ListsTheRivalThenTheMinion()
        {
            var faction = FactionOf(Hull("Nightshade"), Pilot("OrbiterPilot"), Pilot("AggressorPilot"));

            Assert.AreEqual("Rival (Orbiter) \u00b7 Minion (Aggressor)", SectorPages.RankPilots(faction));
        }

        [Test]
        public void RankPilots_MissingPilot_ThrowsNamingTheFaction()
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.name = "Shoal";
            faction.signature = new FactionShip { ship = Hull("Nightshade"), kit = Kit() };

            var ex = Assert.Throws<InvalidOperationException>(() => SectorPages.RankPilots(faction));

            StringAssert.Contains("Shoal", ex.Message);
            StringAssert.Contains("rival pilot", ex.Message);
        }

        private Faction FactionOf(Ship ship, Flight rival, Flight minion)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var kit = Kit();
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = rival };
            faction.minion = new FactionMinion
            {
                ship = ship, kit = kit, pilot = minion,
            };
            faction.elite = new FactionElite { ship = ship };
            return faction;
        }

        private WeaponComponent Kit()
        {
            var host = Track(new GameObject("Kit"));
            host.SetActive(false);
            return host.AddComponent<StubWeapon>();
        }

        private Ship Hull(string name)
        {
            var host = Track(new GameObject(name));
            host.SetActive(false);
            return host.AddComponent<Ship>();
        }

        private Flight Pilot(string name)
        {
            var host = Track(new GameObject(name));
            host.SetActive(false);
            return host.AddComponent<NamedPilot>();
        }

        private sealed class NamedPilot : Flight
        {
            public override void Initialize(in ShipControl control) { }
        }

        private sealed class StubWeapon : WeaponComponent
        {
            public override Combat.Projectiles.ProjectileBase Fire(UnityEngine.Vector3 targetPoint,
                Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }

        private Sector Layout(string name)
        {
            var root = Track(new GameObject(name));
            root.SetActive(false);
            return root.AddComponent<Sector>();
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }
    }
}
