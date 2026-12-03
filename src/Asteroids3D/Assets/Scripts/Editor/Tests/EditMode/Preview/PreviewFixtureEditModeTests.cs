using System;
using System.Collections.Generic;
using Asteroids.Fields;
using Game;
using Game.Preview;
using Game.Preview.Fixtures;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using Tests.EditMode.Sectors;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Bootstrap")]
    public class PreviewFixtureEditModeTests
    {
        private readonly List<Object> trash = new();
        private Sector layout;
        private Sector sourceLayout;
        private EliteProfile eliteA;
        private EliteProfile eliteB;
        private AsteroidFieldSettings fieldA;
        private AsteroidFieldSettings fieldB;
        private LocaleSky localeA;
        private LocaleSky localeB;
        private SectorPacing second;
        private RunSector source;
        private SectorRun run;

        [SetUp]
        public void SetUp()
        {
            layout = ScratchDeals.BareLayout(trash, "VeinLayout");
            sourceLayout = ScratchDeals.BareLayout(trash, "SourceLayout");
            eliteA = Track(ScriptableObject.CreateInstance<EliteProfile>());
            eliteB = Track(ScriptableObject.CreateInstance<EliteProfile>());
            fieldA = Track(ScriptableObject.CreateInstance<AsteroidFieldSettings>());
            fieldB = Track(ScriptableObject.CreateInstance<AsteroidFieldSettings>());
            localeA = Locale("LocaleA");
            localeB = Locale("LocaleB");
            second = ScratchDeals.Pacing(trash, new PacingBlock
            {
                elite = eliteA,
                phases = new[] { new SectorPhase { seconds = 4 } },
                rivalCap = 2,
                minionCap = 3,
                patrols = 2,
                searchSeconds = 30f,
                repairStations = 1,
                modStations = 1,
                armories = 3,
                field = fieldA,
            }, "Second");
            source = ScratchDeals.RunSector(trash, "SourceSector", sourceLayout, skies: new[] { localeA },
                first: ScratchDeals.Pacing(trash, new PacingBlock(), "First"), second: second,
                third: ScratchDeals.Pacing(trash, new PacingBlock(), "Third"));
            run = Track(SectorRun.Create(source));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [Test]
        public void UntickedFields_FollowTheSourcesPacingAtItsPosition()
        {
            var fixture = Linked(Own());

            var resolved = fixture.Resolve(run, 0);
            AssertPacing(resolved, eliteA, second.block.phases, 2, fieldA);
            Assert.AreSame(source.Faction, resolved.Faction);
            Assert.AreSame(localeA, resolved.Sky, "an unticked sky is the source's first");
            Assert.AreEqual(0, resolved.Position, "it lands where the caller's deal puts it, not at its pacing tier");
            Assert.AreSame(layout, resolved.Layout);

            second.block.elite = eliteB;
            second.block.phases = new[] { new SectorPhase { seconds = 8 } };
            second.block.patrols = 7;
            second.block.field = fieldB;

            resolved = fixture.Resolve(run, 0);
            AssertPacing(resolved, eliteB, second.block.phases, 7, fieldB);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void Position_IsTheCallersLanding_WhileThePacingTierOnlyPicksTheValues(int landing)
        {
            var resolved = Linked(Own()).Resolve(run, landing);

            Assert.AreEqual(landing, resolved.Position);
            Assert.AreEqual(second.block.patrols, resolved.Pacing.patrols, "the second tier's pacing, wherever it lands");
            Assert.AreSame(second.block.elite, resolved.Pacing.elite);
        }

        [Test]
        public void TickedFields_KeepTheirOwnValue_AndUntickedOnesTheSources()
        {
            var values = Own();
            var fixture = Linked(values, PreviewFixtureOwn.Patrols | PreviewFixtureOwn.Waves | PreviewFixtureOwn.Elite |
                PreviewFixtureOwn.Field | PreviewFixtureOwn.Armories | PreviewFixtureOwn.WaveCap |
                PreviewFixtureOwn.SearchSeconds | PreviewFixtureOwn.RepairStations | PreviewFixtureOwn.ModStations);

            var resolved = fixture.Resolve(run, 0);
            AssertPacing(resolved, eliteB, values.phases, 9, fieldB);
            Assert.AreEqual(9, resolved.Pacing.armories);
            Assert.AreEqual(7, resolved.Pacing.rivalCap);
            Assert.AreEqual(9, resolved.Pacing.minionCap);
            Assert.AreEqual(12f, resolved.Pacing.searchSeconds);
            Assert.AreEqual(4, resolved.Pacing.repairStations);
            Assert.AreEqual(3, resolved.Pacing.modStations);

            fixture.own = PreviewFixtureOwn.Patrols;
            resolved = fixture.Resolve(run, 0);
            Assert.AreEqual(9, resolved.Pacing.patrols);
            AssertPacing(resolved, eliteA, second.block.phases, 9, fieldA);
            Assert.AreEqual(3, resolved.Pacing.armories);
            Assert.AreEqual(2, resolved.Pacing.rivalCap);
            Assert.AreEqual(3, resolved.Pacing.minionCap);
            Assert.AreEqual(30f, resolved.Pacing.searchSeconds);
            Assert.AreEqual(1, resolved.Pacing.repairStations);
            Assert.AreEqual(1, resolved.Pacing.modStations);
        }

        [Test]
        public void TickedSky_ShowsTheFixturesSky_EvenOneOutsideTheSourcesList()
        {
            var fixture = Linked(Own(), PreviewFixtureOwn.Sky);
            fixture.sky = localeB;

            Assert.AreSame(localeB, fixture.Resolve(run, 0).Sky);

            fixture.own = PreviewFixtureOwn.None;
            Assert.AreSame(localeA, fixture.Resolve(run, 0).Sky);
        }

        [Test]
        public void Resolve_DoesNotMutateTheSourcesPacing()
        {
            var fixture = Linked(Own(), PreviewFixtureOwn.Patrols);
            var phases = second.block.phases;

            var resolved = fixture.Resolve(run, 0);
            resolved.Pacing.patrols = 99;
            resolved.Pacing.elite = eliteB;
            resolved.Pacing.phases = Array.Empty<SectorPhase>();

            Assert.AreEqual(2, second.block.patrols);
            Assert.AreSame(eliteA, second.block.elite);
            Assert.AreSame(phases, second.block.phases);
            Assert.AreNotSame(second.block, resolved.Pacing);
        }

        [Test]
        public void ANullSource_ThrowsNamingTheLayout()
        {
            var fixture = new PreviewFixture { layout = layout, values = new PacingBlock() };
            var ex = Assert.Throws<InvalidOperationException>(() => fixture.Resolve(run, 0));
            Assert.That(ex.Message, Does.Contain("VeinLayout").And.Contain("no run sector"));
        }

        [Test]
        public void ASourceOutsideTheRun_ThrowsNamingTheLayoutAndTheSource()
        {
            var foreign = ScratchDeals.RunSector(trash, "ForeignSector", sourceLayout, skies: new[] { localeB });
            var fixture = new PreviewFixture { layout = layout, source = foreign, values = new PacingBlock() };
            var ex = Assert.Throws<InvalidOperationException>(() => fixture.Resolve(run, 0));
            Assert.That(ex.Message, Does.Contain("VeinLayout").And.Contain("ForeignSector"));
        }

        private PreviewFixture Linked(PacingBlock values, PreviewFixtureOwn own = PreviewFixtureOwn.None) =>
            new() { layout = layout, source = source, pacingTier = 1, own = own, values = values };

        private PacingBlock Own() => new()
        {
            elite = eliteB,
            phases = new[] { new SectorPhase { seconds = 1 } },
            rivalCap = 7,
            minionCap = 9,
            patrols = 9,
            searchSeconds = 12f,
            repairStations = 4,
            modStations = 3,
            armories = 9,
            field = fieldB,
        };

        private void AssertPacing(DealtSector resolved, EliteProfile elite, SectorPhase[] phases, int patrols,
            AsteroidFieldSettings field)
        {
            Assert.AreSame(layout, resolved.Layout);
            Assert.AreSame(elite, resolved.Pacing.elite);
            Assert.AreSame(phases, resolved.Pacing.phases);
            Assert.AreEqual(patrols, resolved.Pacing.patrols);
            Assert.AreSame(field, resolved.Pacing.field);
        }

        private LocaleSky Locale(string name)
        {
            var root = Track(new GameObject(name));
            root.SetActive(false);
            return root.AddComponent<LocaleSky>();
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }
    }
}
