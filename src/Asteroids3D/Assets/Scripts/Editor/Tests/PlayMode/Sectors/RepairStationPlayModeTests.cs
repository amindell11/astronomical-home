#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped repair station, which no run sector places today: the one record of its supply, visits and windows.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class RepairStationPlayModeTests : FindStationFixture
    {
        private readonly List<RepairCall> calls = new();
        private Ship hero;
        private SectorHunt hunt;
        private WaveDirector director;
        private RepairStation module;

        private float Hull => hero.Damage.Health.Pct;

        [TearDown]
        public override void TearDown()
        {
            calls.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator SittingInTheStation_RepairsAtTheRate_UntilTheSupplyIsSpent_ThenItGoesDark()
        {
            yield return Place(supply: .4f, count: 2);
            var first = module.Stations[0];
            var second = module.Stations[1];
            Assert.IsEmpty(Beats, "Nothing is raised before the hero arrives.");
            AssertFinds(module, first, second);

            hero.Damage.Health.SetFraction(.3f);
            yield return FlyTo(hero, first.Position);
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, Beats);

            var before = Hull;
            yield return null;
            Assert.AreEqual(.5f * Time.deltaTime, Hull - before, 1e-4f, "Each frame inside heals the rate times the frame.");

            yield return WaitSeconds(() => first.Spent, 3f);
            Assert.AreEqual(.7f, Hull, 1e-4f, "The station gives exactly its supply.");
            Assert.IsFalse(first.Lit.activeSelf, "A spent station goes dark.");
            AssertFinds(module, second);

            hero.Damage.Health.SetFraction(.5f);
            yield return null;
            yield return null;
            Assert.AreEqual(.5f, Hull, 1e-4f, "A dark station repairs nothing.");
            Assert.AreEqual(2, Beats.Count, "The arrival events fire once.");

            Assert.AreEqual(.4f, second.SupplyLeft, "The other station keeps its own supply.");
            yield return FlyTo(hero, second.Position);
            Assert.Greater(Hull, .5f, "The other station gives a visit of its own.");
            Assert.AreEqual(.4f, second.SupplyLeft + (Hull - .5f), 1e-3f, "It draws on its own supply.");
            Assert.AreEqual(4, Beats.Count, "Each station raises its own first arrival.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ALullWindow_RelightsAClosedStation_AndItRepairs_ThenGoesDarkAgain()
        {
            yield return Place(supply: 1f, waves: true);
            var station = module.Stations[0];
            var guided = NewRepairStation(1f, 1, NewHunt(hero, holdsForModPick: true));
            Drive(guided.Setup(Context(hero)));

            var find = Objectives.Finds.Single();
            Assert.AreEqual(FindOffer.Repair, find.Offer);
            Assert.IsFalse(find.Wanted, "A full hull wants no repair.");
            hero.Damage.Health.SetFraction(.2f);
            yield return null;
            Assert.IsTrue(find.Wanted, "A badly hurt hero wants the station.");

            yield return FlyTo(hero, station.Position);
            yield return FlyTo(hero, Away(station));
            Assert.IsFalse(find.Wanted, "A used visit is not wanted again this opening.");
            var left = station.SupplyLeft;
            Assert.Less(left, 1f, "test premise: the station is part used");

            RaiseAlarm(hunt);
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "The station stays lit through the gap after the alarm.");
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf, "The release darkens the station.");
            Assert.AreEqual(left, station.SupplyLeft, "A closed station keeps its supply.");
            AssertFinds(module);

            OpenLull();
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "A lull window lights the station.");
            AssertFinds(module, station);
            var hull = Hull;
            yield return FlyTo(hero, station.Position);
            Assert.Greater(Hull, hull, "A relit station repairs.");
            Assert.Less(station.SupplyLeft, left);

            hull = Hull;
            left = station.SupplyLeft;
            director.Advance(56f);
            director.Observe(56f, 1);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf, "The station goes dark when the window ends.");
            Assert.AreEqual(left, station.SupplyLeft, "Going dark again keeps the supply.");
            AssertFinds(module);
            yield return null;
            Assert.AreEqual(hull, Hull, 1e-4f, "A dark station repairs nothing.");
            Assert.AreEqual(2, Beats.Count, "Relighting raises no second arrival.");
            Assert.IsFalse(guided.Stations[0].Body.activeSelf, "A guided opening keeps its repairs dark.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AFullArrival_StartsItsVisitOnTheFirstDamage_AndToppingOut_EndsRepairsForTheOpening()
        {
            yield return Place(supply: 1f, count: 2);
            var station = module.Stations[0];
            hero.Damage.Health.SetFraction(1f - 5e-5f);
            var scratched = Hull;
            Assert.IsTrue(Full() && scratched < 1f, "test premise: inside full tolerance, short of exactly full");

            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.AreEqual(new[] { "arrived Repair", "claimed Repair" }, Beats, "a healthy arrival keeps its first arrival");
            Assert.AreEqual(1f, station.SupplyLeft, "a healthy arrival uses nothing");
            Assert.AreEqual(scratched, Hull, "a tolerated remainder does not start a visit");

            hero.Damage.Health.SetFraction(.9f);
            yield return WaitSeconds(Full, 2f);
            Assert.IsTrue(Full(), "damage while parked starts the visit");
            Assert.AreEqual(.9f, station.SupplyLeft, 1e-3f);
            CollectionAssert.AreEqual(new[] { RepairCallReason.VisitComplete }, Reasons());

            hero.Damage.Health.SetFraction(.5f);
            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.AreEqual(.5f, Hull, 1e-4f,
                "a topped-out visit repairs no more this opening, even after flying back in");
            Assert.AreEqual(1, calls.Count);
            Assert.AreEqual(2, Beats.Count, "coming back raises no second arrival");

            var other = module.Stations[1];
            yield return FlyTo(hero, other.Position);
            Assert.That(Hull, Is.InRange(.50001f, .99f), "test premise: the other station has started repairing");
            var remaining = other.SupplyLeft;
            hero.Damage.Health.Restore(hero.Damage.Health.MaxValue);
            yield return null;
            hero.Damage.Health.SetFraction(.5f);
            yield return null;
            Assert.AreEqual(.5f, Hull, 1e-4f, "a hull filled by a kill heal ends the visit too");
            Assert.AreEqual(remaining, other.SupplyLeft);

            Drive(module.Teardown(Context(hero)));
            Assert.IsFalse(calls[0].Due, "a torn-down sector's calls are never said");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingOut_EndsTheVisitSilently_AndOnlyALaterOpeningRepairsAgain()
        {
            yield return Place(supply: 1f, waves: true);
            var station = module.Stations[0];
            hero.Damage.Health.SetFraction(.2f);
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.Greater(Hull, .2f, "test premise: the visit started");

            yield return FlyTo(hero, Away(station));
            hero.Damage.Health.SetFraction(.3f);
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.AreEqual(.3f, Hull, 1e-4f, "flying out ended the visit for this opening");
            Assert.IsEmpty(calls, "flying out is silent");

            ShipTestFactory.MoveKinematicShip(hero, Away(station));
            yield return new WaitForFixedUpdate();
            RaiseAlarm(hunt);
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsFalse(station.Lit.activeSelf);
            Assert.IsEmpty(calls, "a pilot flying out as the wave closes the cradle gets no interruption call");
            yield return FlyTo(hero, station.Position);
            yield return null;
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveClosed }, Reasons());

            OpenLull();
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "test premise: the lull reopens the cradle");
            Assert.AreEqual(.3f, Hull, 1e-4f, "flying in while dark cannot reserve the next repair visit");

            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.Greater(Hull, .3f, "a pilot who was away gets a new visit in a later opening");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AVisitTheWaveCloses_IsCalledOut_AndOnlyAFreshEntryRepairsWhenItReopens(
            [Values] bool parkedThrough)
        {
            yield return Place(supply: 1f, waves: true);
            var station = module.Stations[0];
            hero.Damage.Health.SetFraction(.2f);
            yield return FlyTo(hero, station.Position);
            yield return null;
            Assert.Greater(Hull, .2f, "test premise: the visit started");

            RaiseAlarm(hunt);
            ReleaseHunt(hunt);
            yield return null;
            CollectionAssert.AreEqual(new[] { RepairCallReason.WaveInterrupted }, Reasons());
            Assert.IsTrue(calls[0].Due, "the pilot is still in the cradle");
            var hull = Hull;

            if (!parkedThrough)
            {
                yield return FlyTo(hero, Away(station));
                ShipTestFactory.MoveKinematicShip(hero, station.Position);
                yield return new WaitForFixedUpdate();
            }
            OpenLull();
            yield return null;
            yield return null;
            Assert.IsTrue(station.Lit.activeSelf, "test premise: the lull reopens the cradle");
            Assert.AreEqual(1, calls.Count, "the reopening says nothing");
            if (parkedThrough)
            {
                Assert.AreEqual(hull, Hull, 1e-4f, "parking through the reopening heals nothing");
                yield return FlyTo(hero, Away(station));
                yield return FlyTo(hero, station.Position);
                yield return null;
            }
            Assert.Greater(Hull, hull, "a fresh entry in the later opening starts a new visit");
        }

        private IEnumerator Place(float supply, bool waves = false, int count = 1)
        {
            UnityEngine.Random.InitState(1319);
            hero = SpawnHero();
            if (waves)
            {
                hunt = NewHunt(hero);
                director = Track(new GameObject("WaveDirector")).AddComponent<WaveDirector>();
                var phase = new SectorPhase { seconds = 40f, waveEvery = 20f };
                director.Configure(new[] { phase, phase }, lullSeconds: 5f);
                director.BeginSchedule(0f);
            }
            module = NewRepairStation(supply, count, waves ? hunt : null, waves ? director : null);
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;
        }

        private RepairStation NewRepairStation(float supply, int count, SectorHunt opening, WaveDirector lulls = null)
        {
            var feel = Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>());
            feel.repairPerSecond = .5f;
            feel.supply = supply;
            feel.lullGraceSeconds = 10f;
            var station = NewStation<RepairStation>("Repair Station");
            station.Configure(feel, Distance, opening, Distance, lulls, count);
            station.CrewCalled += calls.Add;
            return station;
        }

        private void OpenLull()
        {
            director.Advance(41f);
            director.Observe(41f, 0);
            Assert.IsTrue(director.Phase.InLull);
        }

        private RepairCallReason[] Reasons() => calls.Select(call => call.Reason).ToArray();

        private bool Full() => Hull >= 1f - 1e-4f;

        private static IEnumerator WaitSeconds(Func<bool> done, float seconds)
        {
            var deadline = Time.time + seconds;
            while (!done() && Time.time < deadline)
                yield return null;
        }
    }
}
#endif
