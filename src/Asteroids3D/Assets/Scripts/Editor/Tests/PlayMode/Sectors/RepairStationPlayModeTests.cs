#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Objectives;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Sectors.Factions;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped repair station prefab with a scratch feel: it shows on a point its distance from the hero's start, repairs hull at the feel's rate while the hero sits in it, draws on its supply only for what it heals, and goes dark when the supply is spent. The hunt's release darkens it and the supply stays; a lull window lights it and it repairs, then it goes dark when the window ends. It places a set of stations apart with a supply each, stays live in a sector with no hunt, raises its arrival events once, and is a find on the objective service while it is lit.</summary>
    [TestFixture]
    [Category("Sectors")]
    [Category("RequiresLfsPng")]
    public class RepairStationPlayModeTests : PlayModeWorldFixture
    {
        private const string StationPath = "Assets/Prefabs/Objectives/Repair Station.prefab";
        private const float Distance = 40f;
        private const int SectorIndex = 2;
        private const float Spacing = 40f;
        private const float AlarmGrace = 5f;

        private readonly List<Object> _created = new();
        private readonly List<string> _beats = new();
        private readonly List<RepairCall> _calls = new();
        private ObjectiveService _objectives;
        private Sector _sector;
        private float alarmAt;
        private Ship _hero;
        private SectorHunt _hunt;
        private WaveDirector _director;
        private RepairStation _module;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            _objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            _sector = Track(new GameObject("Sector")).AddComponent<Sector>();
        }

        [TearDown]
        public override void TearDown()
        {
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            _beats.Clear();
            _calls.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator SittingInTheStation_RepairsAtTheRate_UntilTheSupplyIsSpent_ThenItGoesDark()
        {
            var hero = SpawnHero();
            var module = NewStation(repairPerSecond: .5f, supply: .4f);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            var models = station.Body.GetComponentsInChildren<StationModel>(true);
            Assert.AreEqual(1, models.Length, "The station body holds the sector faction's dressed model.");
            Assert.AreEqual(
                TestAssets.RunSector("shoal").StationDress
                    .ModelFor(StationKind.Repair).name,
                models[0].name, "Setup replaced the plain model with the sector faction's dressed repair dock.");
            Assert.IsFalse(station.Body.activeSelf, "The station hides until its first tick places it.");
            yield return null;
            yield return null;

            Assert.IsTrue(station.Body.activeSelf);
            Assert.IsTrue(station.Lit.activeSelf);
            Assert.AreEqual(Distance, PlaneDistance(station.Position, hero.transform.position), .01f,
                "The station is placed its distance from the hero's start.");
            Assert.IsEmpty(_beats, "Nothing is raised before the hero arrives.");
            AssertFinds(module, station);

            hero.Damage.Health.SetFraction(.3f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, _beats);

            var before = hero.Damage.Health.Pct;
            yield return null;
            Assert.AreEqual(.5f * Time.deltaTime, hero.Damage.Health.Pct - before, 1e-4f,
                "Each frame inside heals the rate times the frame.");

            yield return WaitSeconds(() => station.Spent, 3f);
            Assert.IsTrue(station.Spent);
            Assert.AreEqual(.7f, hero.Damage.Health.Pct, 1e-4f, "The station gives exactly its supply.");
            Assert.IsFalse(station.Lit.activeSelf, "A spent station goes dark.");
            AssertFinds(module);

            hero.Damage.Health.SetFraction(.5f);
            yield return null;
            yield return null;
            Assert.AreEqual(.5f, hero.Damage.Health.Pct, 1e-4f, "A dark station repairs nothing.");
            Assert.AreEqual(2, _beats.Count, "The arrival events fire once.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AFullHull_DrawsNoSupply_AndComingBack_RaisesNoSecondArrival()
        {
            var hero = SpawnHero();
            var module = NewStation(repairPerSecond: .5f, supply: 1f);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;

            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.AreEqual(1f, station.SupplyLeft, "A full hull draws nothing from the supply.");
            Assert.AreEqual(2, _beats.Count);

            ShipTestFactory.MoveKinematicShip(hero, station.Position + GamePlane.Right * 100f);
            yield return new WaitForFixedUpdate();
            yield return null;
            hero.Damage.Health.SetFraction(.5f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.Greater(hero.Damage.Health.Pct, .5f, "Coming back repairs again.");
            Assert.Less(station.SupplyLeft, 1f);
            Assert.AreEqual(2, _beats.Count, "Coming back raises no second arrival.");

            AssertFinds(module, station);
            Drive(module.Teardown(Context(hero)));
            Assert.IsFalse(station.Body.activeSelf, "Teardown hides the station.");
            Assert.IsEmpty(_objectives.Finds, "Teardown leaves no finds.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator BeforeTheRelease_AGuidedOpeningKeepsTheStationDark_AndAnOrdinaryHuntLightsIt(
            [Values] bool guided)
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero, holdsForModPick: guided);
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;

            Assert.IsFalse(hunt.Released);
            Assert.AreEqual(!guided, station.Body.activeSelf && station.Lit.activeSelf,
                guided ? "The guided opening keeps the station dark." : "An ordinary hunt's station is lit.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheAlarm_DarkensAnUnusedStation_AndItRaisesNoArrival()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "The station is live before the alarm.");

            RaiseAlarm(hunt);
            yield return null;
            Assert.IsFalse(station.Spent, "The gap leaves the supply.");
            Assert.IsTrue(station.Lit.activeSelf, "The station stays lit through the gap.");
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Spent, "The release leaves the supply.");
            Assert.AreEqual(1f, station.SupplyLeft);
            Assert.IsFalse(station.Lit.activeSelf, "The release darkens the station.");
            AssertFinds(module);

            hero.Damage.Health.SetFraction(.5f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.AreEqual(.5f, hero.Damage.Health.Pct, 1e-4f, "A station darkened by the alarm repairs nothing.");
            Assert.IsEmpty(_beats, "Arriving after the alarm raises nothing.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheAlarm_DarkensAHalfUsedStation_AndTheSupplyStays()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;

            hero.Damage.Health.SetFraction(.2f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return WaitSeconds(() => station.SupplyLeft < .8f, 3f);
            Assert.Less(station.SupplyLeft, .8f, "The hero used part of the supply.");
            Assert.AreEqual(2, _beats.Count);

            RaiseAlarm(hunt);
            yield return null;
            Assert.IsFalse(station.Spent, "The gap leaves what supply remains.");
            Assert.IsTrue(station.Lit.activeSelf, "The station stays lit through the gap.");
            var left = station.SupplyLeft;
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Spent, "The release keeps what supply remains.");
            Assert.AreEqual(left, station.SupplyLeft);
            Assert.IsFalse(station.Lit.activeSelf, "The release darkens a half-used station.");

            var hull = hero.Damage.Health.Pct;
            Assert.Less(hull, 1f);
            yield return null;
            yield return null;
            Assert.AreEqual(hull, hero.Damage.Health.Pct, 1e-4f, "No repair after the alarm.");
            Assert.AreEqual(2, _beats.Count, "The alarm raises no arrival.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ASectorWithNoHunt_KeepsItsStationLive()
        {
            var hero = SpawnHero();
            var module = NewStation(repairPerSecond: .5f, supply: 1f);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            for (var i = 0; i < 10; i++)
                yield return null;
            Assert.IsTrue(station.Lit.activeSelf);
            Assert.AreEqual(1f, station.SupplyLeft);

            hero.Damage.Health.SetFraction(.5f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.Greater(hero.Damage.Health.Pct, .5f, "With no hunt the station repairs.");
            Assert.AreEqual(2, _beats.Count);
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TwoStations_PlaceApart_EachRepairsFromItsOwnSupply_AndTheAlarmDarkensBoth()
        {
            UnityEngine.Random.InitState(1319);
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var module = NewStation(repairPerSecond: .5f, supply: .2f, hunt, count: 2, spacing: Spacing);
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;

            Assert.AreEqual(2, module.Stations.Count);
            var first = module.Stations[0];
            var second = module.Stations[1];
            Assert.AreNotSame(first.Body, second.Body, "Each station has its own body.");
            foreach (var station in module.Stations)
            {
                Assert.IsTrue(station.Body.activeSelf);
                Assert.IsTrue(station.Lit.activeSelf);
                Assert.AreEqual(Distance, PlaneDistance(station.Position, hero.transform.position), .01f,
                    "Each station is placed its distance from the hero's start.");
            }
            Assert.GreaterOrEqual(PlaneDistance(first.Position, second.Position), Spacing,
                "The stations place at least their spacing apart.");
            AssertFinds(module, first, second);

            hero.Damage.Health.SetFraction(.2f);
            ShipTestFactory.MoveKinematicShip(hero, first.Position);
            yield return new WaitForFixedUpdate();
            yield return WaitSeconds(() => first.Spent, 3f);
            Assert.IsTrue(first.Spent);
            Assert.IsFalse(first.Lit.activeSelf, "The spent station goes dark.");
            Assert.AreEqual(.2f, second.SupplyLeft, "The other station keeps its own supply.");
            Assert.IsTrue(second.Lit.activeSelf);
            AssertFinds(module, second);
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, _beats);

            ShipTestFactory.MoveKinematicShip(hero, second.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.Less(second.SupplyLeft, .2f, "The second station repairs from its own supply.");
            Assert.AreEqual(4, _beats.Count, "Each station raises its own first arrival.");

            RaiseAlarm(hunt);
            yield return null;
            Assert.IsFalse(second.Spent, "A station with supply left stays live through the gap.");
            Assert.IsTrue(second.Lit.activeSelf, "The station stays lit through the gap.");
            var left = second.SupplyLeft;
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsTrue(first.Spent, "A station already spent stays spent.");
            Assert.IsFalse(first.Lit.activeSelf);
            Assert.IsFalse(second.Spent, "The release leaves the other station's supply.");
            Assert.AreEqual(left, second.SupplyLeft);
            Assert.IsFalse(second.Lit.activeSelf, "The release darkens every live station.");
            AssertFinds(module);
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ALullWindow_RelightsAClosedStation_AndItRepairs_ThenGoesDarkAgain()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var director = NewDirector();
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt, director: director);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "The station is live before the alarm.");

            RaiseAlarm(hunt);
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Spent, "The release leaves the supply.");
            Assert.AreEqual(1f, station.SupplyLeft);
            Assert.IsFalse(station.Lit.activeSelf, "The release darkens the station.");
            AssertFinds(module);

            director.Advance(41f);
            director.Observe(41f, 0);
            yield return null;
            Assert.IsTrue(director.Phase.InLull);
            Assert.IsTrue(station.Lit.activeSelf, "A lull window lights the station.");
            Assert.AreEqual(1f, station.SupplyLeft);
            AssertFinds(module, station);

            hero.Damage.Health.SetFraction(.5f);
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.Greater(hero.Damage.Health.Pct, .5f, "A relit station repairs.");
            Assert.Less(station.SupplyLeft, 1f);
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, _beats);

            var hull = hero.Damage.Health.Pct;
            var left = station.SupplyLeft;
            director.Advance(56f);
            director.Observe(56f, 1);
            yield return null;
            Assert.IsFalse(director.InLullWindow(10f));
            Assert.IsFalse(station.Lit.activeSelf, "The station goes dark when the window ends.");
            Assert.IsFalse(station.Spent);
            Assert.AreEqual(left, station.SupplyLeft, "Going dark again keeps the supply.");
            AssertFinds(module);
            yield return null;
            Assert.AreEqual(hull, hero.Damage.Health.Pct, 1e-4f, "A dark station repairs nothing.");
            Assert.AreEqual(2, _beats.Count, "Relighting raises no second arrival.");
        }

        [UnityTest]
        public IEnumerator TheAlarmGrace_DrainsTheFindFromFullTowardEmpty()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf);
            Assert.IsNull(_objectives.Finds.Single().Fill, "No closing time is known before the alarm.");

            hunt.enabled = false;
            RaiseAlarm(hunt);
            yield return null;
            Assert.AreEqual(1f, _objectives.Finds.Single().Fill.Value, 1e-4f,
                "The ring starts full when the grace is first known.");

            hunt.Tick(alarmAt + AlarmGrace * .5f);
            yield return null;
            Assert.AreEqual(.5f, _objectives.Finds.Single().Fill.Value, 1e-4f,
                "Half the grace leaves half the ring.");

            hunt.Tick(alarmAt + AlarmGrace - 1f);
            yield return null;
            Assert.AreEqual(.2f, _objectives.Finds.Single().Fill.Value, 1e-4f,
                "The ring keeps falling toward empty.");
            Assert.IsTrue(station.Lit.activeSelf, "Grace still left keeps the station open.");

            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf, "The station closes as the grace runs out.");
            Assert.IsEmpty(_objectives.Finds);
        }

        [UnityTest]
        public IEnumerator ALull_DrainsTheFindThroughItsGrace_AndClosesTheStationAtZero()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var director = NewDirector();
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt, director: director);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;

            RaiseAlarm(hunt);
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf, "The release closes the station before the lull.");

            director.Advance(41f);
            director.Observe(41f, 1);
            Assert.IsTrue(director.Phase.InLull);
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "The lull opens the station.");
            Assert.AreEqual(1f, _objectives.Finds.Single().Fill.Value, 1e-4f,
                "The ring starts full at the first known closing time.");

            director.Advance(48f);
            director.Observe(48f, 1);
            Assert.IsTrue(director.InLullWindow(10f), "The grace after the lull is still open.");
            yield return null;
            Assert.AreEqual(.5f, _objectives.Finds.Single().Fill.Value, 1e-4f,
                "The ring falls across the lull and its grace.");

            director.Advance(55f);
            director.Observe(55f, 1);
            yield return null;
            Assert.IsFalse(director.InLullWindow(10f), "The window has run out.");
            Assert.IsFalse(station.Lit.activeSelf, "The station closes as the ring runs out.");
            Assert.IsEmpty(_objectives.Finds);
        }

        [UnityTest]
        public IEnumerator WithNoHuntAndNoDirector_TheFindStaysUnfilled()
        {
            var hero = SpawnHero();
            var module = NewStation(repairPerSecond: .5f, supply: 1f);
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(module.Stations[0].Lit.activeSelf);
            Assert.IsNull(_objectives.Finds.Single().Fill);
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AFullArrival_StartsItsVisitOnTheFirstDamage_AndToppingOut_EndsRepairsForTheOpening()
        {
            yield return Place(supply: 1f);
            var station = _module.Stations[0];

            yield return FlyTo(station.Position);
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, _beats, "a healthy arrival keeps its first arrival");
            Assert.AreEqual(1f, station.SupplyLeft, "a healthy arrival uses nothing");

            _hero.Damage.Health.SetFraction(.9f);
            yield return WaitSeconds(Full, 2f);
            Assert.IsTrue(Full(), "damage while parked starts the visit");
            Assert.AreEqual(.9f, station.SupplyLeft, 1e-3f);
            CollectionAssert.AreEqual(new[] { RepairCallReason.VisitComplete }, Reasons());

            _hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(Away(station));
            yield return FlyTo(station.Position);
            Assert.AreEqual(.5f, _hero.Damage.Health.Pct, 1e-4f,
                "a topped-out visit repairs no more this opening, even after flying back in");
            Assert.AreEqual(1, _calls.Count);

            Drive(_module.Teardown(Context(_hero)));
            Assert.IsFalse(_calls[0].Due, "a torn-down sector's calls are never said");
        }

        [UnityTest]
        public IEnumerator AHullWithinFullTolerance_OnAFreshOpening_KeepsTheVisitAndSupply_UntilFreshDamageRepairs()
        {
            yield return Place(supply: 1f);
            var station = _module.Stations[0];
            _hero.Damage.Health.SetFraction(1f - 5e-5f);
            var hull = _hero.Damage.Health.Pct;
            Assert.IsTrue(Full() && hull < 1f, "test premise: inside full tolerance, short of exactly full");

            yield return FlyTo(station.Position);
            Assert.AreEqual(hull, _hero.Damage.Health.Pct, "a tolerated remainder does not start a visit");
            Assert.AreEqual(1f, station.SupplyLeft, "a tolerated remainder draws no supply");
            Assert.IsEmpty(_calls);

            _hero.Damage.Health.SetFraction(.5f);
            yield return null;
            Assert.Greater(_hero.Damage.Health.Pct, .5f, "fresh damage starts a repair");
            Assert.Less(station.SupplyLeft, 1f, "the repair draws supply");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ItsMarkerIsWanted_WhileTheHullIsUnderHalf_UntilTheVisitIsUsed()
        {
            yield return Place(supply: 1f);
            var station = _module.Stations[0];
            var find = _objectives.Finds.Single();
            Assert.AreEqual(FindOffer.Repair, find.Offer);
            Assert.IsFalse(find.Wanted, "A full hull wants no repair.");

            _hero.Damage.Health.SetFraction(.6f);
            yield return null;
            Assert.IsFalse(find.Wanted, "Above half the hull wants no repair.");

            _hero.Damage.Health.SetFraction(.4f);
            yield return null;
            Assert.IsTrue(find.Wanted, "Under half the station is wanted.");

            yield return FlyTo(station.Position);
            yield return WaitSeconds(Full, 3f);
            Assert.IsTrue(Full(), "The visit tops the hull out.");
            _hero.Damage.Health.SetFraction(.3f);
            yield return null;
            Assert.IsFalse(station.Spent);
            Assert.IsFalse(find.Wanted, "A used visit is not wanted again this opening.");
        }

        [UnityTest]
        public IEnumerator AKillHealThatFillsTheHullEndsAnActiveVisit()
        {
            yield return Place(supply: 1f);
            var station = _module.Stations[0];
            var hull = _hero.Damage.Health;
            hull.SetFraction(.2f);
            yield return FlyTo(station.Position);
            Assert.That(hull.Pct, Is.InRange(.20001f, .99f), "The cradle has started repairing.");

            var remaining = station.SupplyLeft;
            hull.Restore(hull.MaxValue);
            yield return null;
            hull.SetFraction(.5f);
            yield return null;

            Assert.AreEqual(.5f, hull.Pct, 1e-4f, "A later hit cannot restart the visit.");
            Assert.AreEqual(remaining, station.SupplyLeft);
            CollectionAssert.AreEqual(new[] { RepairCallReason.VisitComplete }, Reasons());
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingOut_EndsTheVisitSilently_AndOnlyALaterOpeningRepairsAgain()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var director = NewDirector();
            var module = NewStation(repairPerSecond: .5f, supply: 1f, hunt, director: director);
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            yield return null;
            yield return null;

            hero.Damage.Health.SetFraction(.2f);
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.Greater(hero.Damage.Health.Pct, .2f, "test premise: the visit started");

            yield return FlyTo(hero, Away(station));
            hero.Damage.Health.SetFraction(.3f);
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.AreEqual(.3f, hero.Damage.Health.Pct, 1e-4f, "flying out ended the visit for this opening");
            Assert.IsEmpty(_calls, "flying out is silent");

            ShipTestFactory.MoveKinematicShip(hero, Away(station));
            yield return new WaitForFixedUpdate();
            RaiseAlarm(hunt);
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf);
            Assert.IsEmpty(_calls, "a pilot flying out as the wave closes the cradle gets no interruption call");
            yield return FlyTo(hero, station.Position);
            yield return null;
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveClosed }, Reasons());

            director.Advance(41f);
            director.Observe(41f, 0);
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "test premise: the lull reopens the cradle");
            Assert.AreEqual(.3f, hero.Damage.Health.Pct, 1e-4f,
                "flying in while dark cannot reserve the next repair visit");

            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.Greater(hero.Damage.Health.Pct, .3f, "a pilot who was away gets a new visit in a later opening");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AVisitTheWaveCloses_IsCalledOut_AndParkingThroughTheReopening_RepairsNothingUntilAFreshEntry()
        {
            yield return Place(supply: 1f, hunted: true, lulls: true);
            var station = _module.Stations[0];
            _hero.Damage.Health.SetFraction(.2f);
            yield return FlyTo(station.Position);
            Assert.Greater(_hero.Damage.Health.Pct, .2f, "test premise: the visit started");

            yield return Close();
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveInterrupted }, Reasons());
            Assert.IsTrue(_calls[0].Due, "the pilot is still in the cradle");
            var hull = _hero.Damage.Health.Pct;

            _director.Advance(41f);
            _director.Observe(41f, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "test premise: the lull reopens the cradle");
            Assert.AreEqual(hull, _hero.Damage.Health.Pct, 1e-4f, "parking through the reopening heals nothing");
            Assert.AreEqual(1, _calls.Count, "the reopening says nothing");

            yield return FlyTo(Away(station));
            yield return FlyTo(station.Position);
            Assert.Greater(_hero.Damage.Health.Pct, hull, "a fresh entry in the later opening starts a new visit");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingInAsTheCradleReopens_IsAFreshEntry()
        {
            yield return Place(supply: 1f, hunted: true, lulls: true);
            var station = _module.Stations[0];
            _hero.Damage.Health.SetFraction(.9f);
            yield return FlyTo(station.Position);
            yield return WaitSeconds(Full, 2f);
            CollectionAssert.AreEqual(new[] { RepairCallReason.VisitComplete }, Reasons(), "test premise: the visit is used");
            yield return FlyTo(Away(station));
            yield return Close();

            ShipTestFactory.MoveKinematicShip(_hero, station.Position);
            yield return new WaitForFixedUpdate();
            _director.Advance(41f);
            _director.Observe(41f, 0);
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "test premise: the lull reopens the cradle");
            Assert.AreEqual(1, _calls.Count, "flying in as it reopens is no fly-in to a closed cradle");

            _hero.Damage.Health.SetFraction(.5f);
            yield return null;
            yield return null;
            Assert.Greater(_hero.Damage.Health.Pct, .5f, "the fresh entry starts a new visit on the first damage");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingIntoAClosedCradle_DuringWaves_CallsWaveClosed_AndOnceExtractionIsOpen_CallsPostEliteClosed_AndStaysClosed()
        {
            yield return Place(supply: 1f, hunted: true, lulls: true);
            var station = _module.Stations[0];
            yield return Close();
            Assert.IsFalse(station.Lit.activeSelf, "the wave closes the cradle");
            Assert.IsFalse(_director.Phase.InLull, "the waves are still running");

            _hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(station.Position);
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveClosed }, Reasons(),
                "a closed cradle during the waves still says hostiles are out");
            Assert.AreEqual(.5f, _hero.Damage.Health.Pct, 1e-4f, "a closed cradle repairs nothing");
            Assert.IsTrue(_calls[0].Due);

            yield return FlyTo(Away(station));
            Assert.IsFalse(_calls[0].Due);
            OpenExtraction();
            _director.Advance(41f);
            _director.Observe(41f, 0);
            yield return null;
            Assert.IsTrue(_director.InLullWindow(10f), "a lull window that would relight the cradle is open");
            Assert.IsFalse(station.Lit.activeSelf, "extraction keeps the cradle closed through that window");

            yield return FlyTo(station.Position);
            CollectionAssert.AreEqual(
                new[] { RepairCallReason.WaveClosed, RepairCallReason.PostEliteClosed }, Reasons());
            Assert.IsTrue(_calls[1].Due, "the post-elite line is due while the pilot is in the cradle");
            Assert.AreEqual(.5f, _hero.Damage.Health.Pct, 1e-4f, "the closed cradle still repairs nothing");
            Assert.IsFalse(station.Lit.activeSelf);

            yield return FlyTo(Away(station));
            Assert.IsFalse(_calls[1].Due, "leaving drops the post-elite line");
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf, "the cradle stays closed");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingIntoAClosedCradle_IsCalledOutOncePerFlyIn_AndStopsBeingDueOnLeaving()
        {
            yield return Place(supply: 1f, hunted: true);
            var station = _module.Stations[0];
            yield return Close();
            Assert.IsEmpty(_calls, "no announcement to a pilot away from the cradle");

            _hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(station.Position);
            for (var i = 0; i < 5; i++)
                yield return null;
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveClosed }, Reasons(), "one call per fly-in, not per frame");
            Assert.IsTrue(_calls[0].Due);
            Assert.AreEqual(.5f, _hero.Damage.Health.Pct, 1e-4f, "a closed cradle repairs nothing");

            yield return FlyTo(Away(station));
            Assert.IsFalse(_calls[0].Due, "a fly-in line is not said once the pilot has left");
            yield return FlyTo(station.Position);
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveClosed, RepairCallReason.WaveClosed }, Reasons());
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TwoCradles_EachKeepItsOwnVisitAndStock()
        {
            UnityEngine.Random.InitState(1319);
            yield return Place(supply: 1f, count: 2);
            var first = _module.Stations[0];
            var second = _module.Stations[1];

            _hero.Damage.Health.SetFraction(.8f);
            yield return FlyTo(first.Position);
            yield return WaitSeconds(Full, 2f);
            CollectionAssert.AreEqual(new[] { RepairCallReason.VisitComplete }, Reasons());

            _hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(second.Position);
            Assert.Greater(_hero.Damage.Health.Pct, .5f, "the other cradle's visit is its own");
            Assert.AreEqual(1f, second.SupplyLeft + (_hero.Damage.Health.Pct - .5f), 1e-3f, "it draws on its own stock");
            Assert.AreEqual(.8f, first.SupplyLeft, 1e-3f, "the first cradle's stock is untouched");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheLastPlateUnseen_LeavesTheNextFlyInNeutral_ThenOneGrumbleAfterTheReadingIsSharedByLingeringAndReturning()
        {
            yield return Place(supply: .5f);
            var station = _module.Stations[0];
            _hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(station.Position);
            yield return WaitSeconds(() => station.Spent, 3f);
            Assert.IsTrue(Full(), "test premise: the last plate tops the hull out");
            yield return WaitSeconds(() => _calls.Count > 1, 1f);
            CollectionAssert.AreEqual(new[] { RepairCallReason.LastPlate }, Reasons(),
                "only the last plate is called, and unshown it earns no grumble");

            yield return FlyTo(Away(station));
            yield return FlyTo(station.Position);
            Assert.AreEqual(RepairCallReason.ArrivedEmpty, _calls[1].Reason,
                "never shown the dry line, the pilot gets the neutral one");

            const float read = 1f;
            _calls[1].Heard(read);
            yield return FlyTo(Away(station));
            yield return FlyTo(station.Position);
            Assert.AreEqual(2, _calls.Count, "a pilot back before reading the line is not scolded");

            var enteredAt = Time.time;
            yield return WaitSeconds(() => _calls.Count > 2, read + RepairStation.DepartSeconds + 2f);
            Assert.AreEqual(RepairCallReason.LingeringEmpty, _calls[2].Reason);
            Assert.GreaterOrEqual(Time.time - enteredAt, read + RepairStation.DepartSeconds - .1f,
                "the grumble waits out the reading and a moment to fly off");

            yield return FlyTo(Away(station));
            Assert.IsFalse(_calls[2].Due, "a deferred linger is not said once the pilot has left");
            yield return FlyTo(station.Position);
            Assert.AreEqual(RepairCallReason.ReturnedEmpty, _calls[3].Reason,
                "the unshown linger left the grumble for a return");
            _calls[3].Heard(read);

            yield return FlyTo(Away(station));
            yield return FlyTo(station.Position);
            yield return WaitSeconds(() => _calls.Count > 4, read + RepairStation.DepartSeconds + 1f);
            Assert.AreEqual(4, _calls.Count, "after the one grumble the crew goes quiet");
        }

        private IEnumerator Place(float supply, bool hunted = false, bool lulls = false, int count = 1)
        {
            _hero = SpawnHero();
            _hunt = hunted ? NewHunt(_hero) : null;
            _director = lulls ? NewDirector() : null;
            _module = NewStation(repairPerSecond: .5f, supply, _hunt, count, count > 1 ? Spacing : 0f, _director);
            Drive(_module.Setup(Context(_hero)));
            yield return null;
            yield return null;
        }

        private IEnumerator Close()
        {
            RaiseAlarm(_hunt);
            ReleaseHunt(_hunt);
            yield return null;
        }

        private IEnumerator FlyTo(Vector3 point)
        {
            yield return FlyTo(_hero, point);
            yield return null;
        }

        private RepairCallReason[] Reasons() => _calls.Select(call => call.Reason).ToArray();

        private void OpenExtraction()
        {
            _objectives.SetSpineObjective(
                new MissionDefinition("extract", new Dictionary<string, string>()),
                new Dictionary<string, Func<ObjectiveState>>
                {
                    ["extract"] = () => new HeldObjective(ObjectiveType.ExtractionChallenge),
                });
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, _objectives.SpineState);
        }

        private sealed class HeldObjective : ObjectiveState
        {
            public override ObjectiveType StateType { get; }
            public override bool IsComplete => false;
            public HeldObjective(ObjectiveType type) => StateType = type;
            public override void Tick(float deltaTime) { }
        }

        private bool Full() => _hero.Damage.Health.Pct >= 1f - 1e-4f;

        private static Vector3 Away(RepairStation.Station station) => station.Position + GamePlane.Right * 100f;

        private static IEnumerator FlyTo(Ship hero, Vector3 point)
        {
            ShipTestFactory.MoveKinematicShip(hero, point);
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        private Ship SpawnHero() =>
            Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();

        private SectorHunt NewHunt(Ship hero, bool holdsForModPick = false)
        {
            var feel = Track(ScriptableObject.CreateInstance<HuntFeelProfile>());
            feel.alarmGraceSeconds = AlarmGrace;
            var hunt = Track(new GameObject("Hunt")).AddComponent<SectorHunt>();
            hunt.Configure(feel, null, 0f, searchSeconds: 1000f, holdsForModPick: holdsForModPick);
            Drive(hunt.Build(Context(hero)));
            return hunt;
        }

        private void RaiseAlarm(SectorHunt hunt)
        {
            alarmAt = Time.time + 2000f;
            hunt.Tick(alarmAt);
            Assert.IsTrue(hunt.Alarmed, "The search clock ran out.");
            Assert.IsFalse(hunt.Released, "The gap after the alarm has not elapsed.");
        }

        private void ReleaseHunt(SectorHunt hunt)
        {
            hunt.Tick(alarmAt + AlarmGrace);
            Assert.IsTrue(hunt.Released, "The gap after the alarm has elapsed.");
        }

        private WaveDirector NewDirector()
        {
            var director = Track(new GameObject("WaveDirector")).AddComponent<WaveDirector>();
            director.Configure(new[]
            {
                new SectorPhase { seconds = 40f, waveEvery = 20f },
                new SectorPhase { seconds = 40f, waveEvery = 20f },
            }, lullSeconds: 5f);
            director.BeginSchedule(0f);
            return director;
        }

        private RepairStation NewStation(float repairPerSecond, float supply, SectorHunt hunt = null, int count = 1,
            float spacing = 0f, WaveDirector director = null)
        {
            var feel = Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>());
            feel.repairPerSecond = repairPerSecond;
            feel.supply = supply;
            feel.lullGraceSeconds = 10f;
            var prefab = AssetDatabase.LoadAssetAtPath<RepairStation>(StationPath);
            var station = Track(Object.Instantiate(prefab.gameObject)).GetComponent<RepairStation>();
            station.Configure(feel, Distance, hunt, spacing, director, count);
            station.Arrived += kind => _beats.Add($"arrived {kind}");
            station.FindClaimed += kind => _beats.Add($"claimed {kind}");
            station.CrewCalled += _calls.Add;
            return station;
        }

        private SectorBuildContext Context(Ship hero) =>
            new(null, _objectives, true, _sector, default, hero: hero,
                dealt: TestAssets.Dealt("shoal", SectorIndex).Restaged(_sector));

        // Exactly the live stations are finds, in the kind's colour, with the module's icon and find-layer markers.
        private void AssertFinds(RepairStation module, params RepairStation.Station[] live)
        {
            using var serialized = new SerializedObject(module);
            var icon = (Sprite)serialized.FindProperty("icon").objectReferenceValue;
            Assert.IsTrue(icon, "The module carries its find icon.");
            CollectionAssert.AreEquivalent(live.Select(station => station.Body.transform),
                _objectives.Finds.Select(find => find.Target), "Exactly the live stations are finds.");
            var colour = FindColours.Of(module.Kind);
            foreach (var find in _objectives.Finds)
            {
                Assert.AreSame(icon, find.Icon);
                Assert.AreEqual(colour, find.Colour);
            }
            foreach (var station in live)
            {
                var marker = station.Marker;
                Assert.IsTrue(marker.enabled && marker.gameObject.activeInHierarchy, "A live find shows its minimap marker.");
                Assert.AreEqual(LayerMask.NameToLayer("Minimap_Find"), marker.gameObject.layer);
                var block = new MaterialPropertyBlock();
                marker.GetPropertyBlock(block);
                var tint = block.GetColor("_BaseColor");
                Assert.AreEqual(colour.r, tint.r, 1e-3f);
                Assert.AreEqual(colour.g, tint.g, 1e-3f);
                Assert.AreEqual(colour.b, tint.b, 1e-3f);
                Assert.AreEqual(colour.a, tint.a, 1e-3f);
            }
        }

        private static float PlaneDistance(Vector3 a, Vector3 b) => Vector2.Distance(
            GamePlane.WorldPointToPlane(a), GamePlane.WorldPointToPlane(b));

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        private static IEnumerator WaitSeconds(Func<bool> done, float seconds)
        {
            var deadline = Time.time + seconds;
            while (!done() && Time.time < deadline)
                yield return null;
        }

        private T Track<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
#endif
