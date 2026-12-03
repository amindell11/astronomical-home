using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Sectors;
using Game.Preview.Fixtures;
using NUnit.Framework;
using Combat.Weapons;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using Tests.EditMode.Sectors;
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
        public void List_HoldsTheRunSectors_ThenTheirPacingAssets_ThenTheFixtures()
        {
            var run = ScratchDeals.ShippedRun();
            var fixtures = new[]
            {
                new PreviewFixture { layout = Layout("Boss"), pacing = run.Sectors[2].PacingAt(2) },
                new PreviewFixture { layout = Layout("Arena"), pacing = run.Sectors[0].PacingAt(0) },
            };
            var pages = new SectorPages(run, fixtures, Array.Empty<Sector>());
            Assert.That(pages.List.Select(page => page.Name).ToArray(), Is.EqualTo(new[]
            {
                "ShoalSector", "VeilSector", "BastionSector", "Pacing1", "Pacing2", "Pacing3", "Boss", "Arena",
            }));
            Assert.That(pages.List.Select(page => page.Kind).Distinct(), Is.EqualTo(new[]
            {
                SectorPages.PageKind.RunSector, SectorPages.PageKind.Pacing, SectorPages.PageKind.Fixture,
            }));
        }

        [Test]
        public void UsedBy_AllRunSectors_AndAValueOnlySomeUse()
        {
            var run = ScratchDeals.ShippedRun();
            var shoal = run.Sectors[0];
            var boss = Layout("Boss");
            boss.SetIdentity(shoal.Layout.Faction);
            var arena = Layout("Arena");
            arena.SetIdentity(run.Sectors[1].Layout.Faction);
            var fixtures = new[]
            {
                new PreviewFixture { layout = boss, pacing = shoal.PacingAt(0), locale = shoal.Locales[0] },
                new PreviewFixture { layout = arena, pacing = run.Sectors[1].PacingAt(0), locale = shoal.Locales[0] },
            };
            var pages = new SectorPages(run, fixtures, Array.Empty<Sector>());

            var pacing = pages.Uses(pages.List[0]).Single(value => value.Target == shoal.PacingAt(0));
            Assert.AreEqual("all sectors", pacing.UsedBy);

            var faction = pages.Uses(pages.List[0]).Single(value => value.Target == shoal.Layout.Faction);
            Assert.AreEqual("ShoalSector, Boss", faction.UsedBy);
        }

        [Test]
        public void PacingUsers_NamesEachRunSectorAtEachPosition()
        {
            var run = ScratchDeals.ShippedRun();
            var pages = new SectorPages(run, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());
            var second = pages.List.Single(page => page.Name == "Pacing2");

            Assert.AreEqual("Used by ShoalSector, VeilSector, BastionSector at position 2.", pages.PacingUsers(second));
        }

        [Test]
        public void Checks_ABadPacing_ReturnsTheMessageItsDealThrows_OnTheRunSectorAndPacingPages()
        {
            var pacing = ScratchDeals.Pacing(trash, new PacingBlock
            {
                phases = new[] { new SectorPhase { sendsWaves = true, fewestMinions = 2, mostMinions = 0 } },
            }, "Backwards");
            var sector = ScratchDeals.RunSector(trash, "BadSector", first: pacing);
            var run = Track(SectorRun.Create(sector));
            var thrown = Assert.Throws<InvalidOperationException>(() =>
                SectorRun.Stage(sector.Layout, 0, sector.Locales[0], pacing.block));
            StringAssert.Contains(thrown.Message, Assert.Throws<InvalidOperationException>(() => run.InOrder()).Message,
                "the headless deal refuses the run with the same reason");
            var pages = new SectorPages(run, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());

            var expected = new[] { $"At position 1: {thrown.Message}" };
            Assert.That(pages.Checks(pages.List.Single(page => page.Name == "BadSector")), Is.EqualTo(expected));
            Assert.That(pages.Checks(pages.List.Single(page => page.Name == "Backwards")), Is.EqualTo(expected));
        }

        [TestCase("more", "a run holds at most 3")]
        [TestCase("twice", "lists run sector 'SectorA' twice")]
        [TestCase("shared locale", "a locale belongs to one run sector")]
        public void Checks_AMalformedRun_ShowsTheRunsOwnFailure_OnEveryRunSectorAndPacingPage(string fault, string reason)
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

            Assert.That(pages.List.Where(page => page.Kind == SectorPages.PageKind.Pacing), Is.Not.Empty);
            foreach (var page in pages.List)
            {
                Assert.That(pages.Checks(page), Is.EqualTo(new[] { failure }), page.Name);
                Assert.DoesNotThrow(() => pages.Uses(page), page.Name);
                if (page.Kind == SectorPages.PageKind.Pacing)
                    Assert.DoesNotThrow(() => pages.PacingUsers(page), page.Name);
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
                ship = ship, kit = kit, pilot = minion, scale = new ShipScale(0.75f, 1f, 1f, 1f, 0.7f),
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
