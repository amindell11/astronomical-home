#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped mod station: its claims, its windows across the director's lulls, and where a sector's stations stand.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class ModStationPlayModeTests : FindStationFixture
    {
        private const float Spacing = 20f;

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingIn_ClaimsOnce_AndTheStationGoesDark()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            Assert.AreEqual(Sector.StationDress.ModelFor(StationKind.Mod).name, station.Model.name,
                "Setup dresses the station as its sector's faction.");
            Assert.IsFalse(station.Body.activeSelf, "The station hides until a tick places it.");
            yield return null;
            yield return null;

            Assert.IsTrue(station.Body.activeSelf);
            Assert.IsTrue(station.Lit.activeSelf);
            AssertFinds(module, station);
            Assert.AreEqual(0, module.Claims);

            yield return FlyTo(hero, station.Position);
            Assert.AreEqual(new[] { "arrived Mod", "claimed Mod" }, Beats);
            Assert.AreEqual(1, module.Claims, "The fly-in counts one claim.");
            Assert.IsTrue(station.Spent);
            Assert.IsFalse(station.Lit.activeSelf, "A claimed station goes dark.");
            AssertFinds(module);

            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.AreEqual(1, module.Claims, "Coming back claims nothing more.");
            Assert.AreEqual(2, Beats.Count, "The claim events fire once.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Teardown_ClearsTheFinds_AndTheNextSectorStartsUnclaimed()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;

            var body = module.Stations[0].Body;
            yield return FlyTo(hero, module.Stations[0].Position);
            Assert.AreEqual(1, module.Claims);

            Drive(module.Teardown(Context(hero)));
            Assert.IsEmpty(Objectives.Finds, "Teardown leaves no finds.");
            Assert.IsFalse(body.activeSelf, "Teardown hides the station.");

            Drive(module.Setup(Context(hero)));
            Assert.AreEqual(0, module.Claims, "A new sector counts its own claims.");
            yield return null;
            yield return null;
            Assert.IsFalse(module.Stations[0].Spent, "A new sector's stations start unclaimed.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheDirectorsLulls_WindowTheFirstStation_ThenTheRest_UntilTheElite(
            [Values] bool clearedLulls)
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var director = NewDirector(hunt);
            var module = NewModStation(hunt, count: 3);
            Drive(module.Setup(Context(hero)));
            var picked = module.Stations.Select(station => station.Position).ToList();
            var first = module.Stations[0];
            yield return null;
            yield return null;
            AssertWindow(module, first);
            var find = Objectives.Finds.Single();
            Assert.AreEqual(FindOffer.Upgrade, find.Offer);
            Assert.IsTrue(find.Wanted, "An offered mod station is open for a pick.");

            RaiseAlarm(hunt);
            yield return null;
            AssertWindow(module, first);
            ReleaseHunt(hunt);
            yield return null;
            AssertWindow(module);

            Lull(director, clearedLulls, clearedAt: 10f, timedAt: 46f);
            yield return null;
            AssertWindow(module, first);
            Assert.IsFalse(module.Stations[1].Body.activeSelf, "Later stations stay unrevealed until after phase two.");
            At(director, 51f);
            yield return null;
            AssertWindow(module);

            Lull(director, clearedLulls, clearedAt: 52f, timedAt: 92f);
            yield return null;
            AssertWindow(module, module.Stations.ToArray());
            CollectionAssert.AreEqual(picked, module.Stations.Select(station => station.Body.transform.position),
                "A revealed station stands at the point it picked at setup.");
            yield return FlyTo(hero, first.Position);
            Assert.AreEqual(1, module.Claims);
            yield return FlyTo(hero, Vector3.zero);

            // Clears that start each lull early pull the rest of the table in by this much.
            var early = clearedLulls ? 38f : 0f;
            At(director, 100f - early);
            yield return null;
            AssertWindow(module);
            At(director, 136f - early);
            yield return null;
            AssertWindow(module, module.Stations[1], module.Stations[2]);
            At(director, 141f - early);
            yield return null;
            AssertWindow(module);
            yield return FlyTo(hero, module.Stations[1].Position);
            Assert.AreEqual(1, module.Claims, "Nothing claims after the closing lull.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AtSetup_ALeadingModStation_StandsAheadOfTheHero_AndEveryStationKeepsItsSpacing(
            [Values] bool leadsAhead, [Values] bool holdsForModPick)
        {
            Random.InitState(1871);
            var hero = SpawnHero();
            ShipTestFactory.MoveKinematicShip(hero, new Vector3(12f, -7f, 0f));
            var start = Sector.transform.position = hero.transform.position;
            var hunt = NewHunt(hero, holdsForModPick);
            var ahead = start + hero.transform.up * OpeningLayout.LeadDistance;

            var repairs = NewStation<RepairStation>("Repair Station");
            repairs.Configure(Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>()), OpeningLayout.LeadDistance,
                spacing: Spacing, repairStations: 2);
            var mods = NewStation<ModStation>("Mod Station");
            mods.Configure(OpeningLayout.LeadDistance, hunt, Spacing, repairs, 2, leadsAhead);
            var armory = NewStation<Armory>("Armory");
            armory.Configure(OpeningLayout.LeadDistance, spacing: Spacing, armories: 1,
                spacedFrom: new FindStation[] { repairs, mods });
            var kinds = new FindStation[] { repairs, mods, armory };
            Sector.SetManifest(null, null, kinds.ToArray<SectorModule>());
            foreach (var kind in kinds)
                Drive(kind.Setup(Context(hero)));

            Assert.AreEqual(holdsForModPick, hunt.WaitsForPick, "The hunt's own setting alone decides whether it waits.");
            Assert.AreEqual(leadsAhead, PlaneDistance(mods.Stations[0].Position, ahead) < .01f,
                "Only a leading mod station stands straight ahead of the hero, whatever the hunt holds.");
            var points = kinds.SelectMany(kind => kind.Stations).Select(station => station.Position).ToArray();
            Assert.AreEqual(5, points.Length);
            for (var i = 0; i < points.Length; i++)
            {
                Assert.AreEqual(OpeningLayout.LeadDistance, PlaneDistance(points[i], start), .01f);
                for (var j = i + 1; j < points.Length; j++)
                    Assert.GreaterOrEqual(PlaneDistance(points[i], points[j]), Spacing,
                        "Stations of every kind stand clear of each other, those placed before the lead too.");
            }
            yield break;
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AuthoredSites_AreDrawnAtRandom_ButTheLeadStationReplacesTheFirstModSite([Values] bool repairsFirst)
        {
            var hero = SpawnHero();
            var berths = new[] { new Vector2(60f, -60f), new Vector2(220f, -55f) };
            var yard = new Vector2(150f, 5f);
            var repairs = NewStation<RepairStation>("Repair Station");
            repairs.Configure(Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>()), Distance, repairStations: 1);
            AuthorSites(repairs, berths);
            var mods = NewStation<ModStation>("Mod Station");
            mods.Configure(Distance, modStations: 2, leadsAhead: true);
            AuthorSites(mods, new Vector2(0f, -60f), yard);
            var order = repairsFirst ? new FindStation[] { repairs, mods } : new FindStation[] { mods, repairs };
            Sector.SetManifest(null, null, order.ToArray<SectorModule>());

            var drawn = new HashSet<Vector2>();
            for (var seed = 0; seed < 32 && drawn.Count < berths.Length; seed++)
            {
                Random.InitState(seed);
                foreach (var kind in order) Drive(kind.Setup(Context(hero)));
                CollectionAssert.AreEqual(new[] { new OpeningLayout(Vector2.zero).Station, yard },
                    mods.Stations.Select(station => GamePlane.WorldPointToPlane(station.Position)));
                drawn.Add(GamePlane.WorldPointToPlane(repairs.Stations.Single().Position));
                foreach (var kind in order) Drive(kind.Teardown(Context(hero)));
            }
            CollectionAssert.AreEquivalent(berths, drawn, "A lone station stands at either authored site.");
            yield break;
        }

        private static void AuthorSites(FindStation kind, params Vector2[] offsets) => Set(kind, "authoredOffsets", property =>
        {
            property.arraySize = offsets.Length;
            for (var i = 0; i < offsets.Length; i++) property.GetArrayElementAtIndex(i).vector2Value = offsets[i];
        });

        // Three 40 s phases from a 5 s opening lull, 5 s lulls between, and a closing lull before the elite.
        private WaveDirector NewDirector(SectorHunt hunt)
        {
            var phase = new SectorPhase { seconds = 40f, waveEvery = 100f, sendsWaves = true, fewestMinions = 1, mostMinions = 1 };
            var director = Track(new GameObject("WaveDirector")).AddComponent<WaveDirector>();
            director.Configure(new[] { phase, phase, phase }, lullSeconds: 5f, openingLullSeconds: 5f, hunt: hunt,
                elite: director.gameObject.AddComponent<EliteEncounter>());
            director.BeginSchedule(0f);
            Sector.SetManifest(null, new SectorSpawner[] { director }, null);
            return director;
        }

        private static void At(WaveDirector director, float time)
        {
            director.Advance(time);
            director.Observe(time, 1);
        }

        // A cleared lull starts once its phase's wave is out and nothing is alive; a timed one follows the authored end.
        private static void Lull(WaveDirector director, bool cleared, float clearedAt, float timedAt)
        {
            if (!cleared)
            {
                At(director, timedAt);
                return;
            }
            director.Advance(clearedAt);
            director.WaveDue(clearedAt);
            director.Arrived(clearedAt);
            director.Advance(clearedAt, 0);
            director.Observe(clearedAt, 0);
            Assert.IsTrue(director.Phase.InLull);
        }

        private ModStation NewModStation(SectorHunt hunt = null, int count = 1)
        {
            var module = NewStation<ModStation>("Mod Station");
            module.Configure(Distance, hunt, count > 1 ? Spacing : 0f, modStations: count);
            return module;
        }

        // Exactly the offered stations are lit and marked; the rest are dark or not yet revealed.
        private void AssertWindow(ModStation module, params FindStation.Station[] live)
        {
            AssertFinds(module, live);
            for (var i = 0; i < module.Stations.Count; i++)
            {
                var station = module.Stations[i];
                Assert.AreEqual(live.Contains(station), module.Offered(i));
                Assert.AreEqual(live.Contains(station), station.Lit.activeInHierarchy);
            }
        }
    }
}
#endif
