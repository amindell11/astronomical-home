#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Pilots;
using AI.Scanning;
using Combat.Weapons;
using Damage;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Ships;
using Loot;
using Ships.Mods;
using Ships.Visuals;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.PlayMode.Sectors
{
    /// <summary>A sector's hunt with real patrols. Sight or hits fill one meter, and a full meter is the alarm that brings the waves after a gap. A patrol that sees the hero leaves its route, chases to the last-seen point, searches past it, and goes home when the meter empties. It holds fire until the alarm.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorHuntPlayModeTests : PlayModeWorldFixture
    {
        private const string PatrolPilotPath = "Assets/Prefabs/Pilots/AggressorPilot.prefab";
        private const string PatrolKitPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const float SpawnDistance = 30f;
        private const int SectorIndex = 1;

        private UnitService _unitService;
        private ObjectiveService _objectives;
        private readonly List<Object> _created = new();
        private readonly List<string> _beats = new();
        private Faction _faction;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            _objectives = Track(new GameObject("ObjectiveService")).AddComponent<ObjectiveService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            _beats.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PatrolThatSeesTheHero_FillsTheMeter_ThenTheGapOpensPhaseOne()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 20f, searchSeconds: 60f, spotFillSeconds: .4f, alarmGraceSeconds: .5f,
                routeSpeed: 0f);
            var (sector, director) = NewPhasedSector(hunt, hero);
            yield return sector.Setup();
            yield return null;
            yield return null;
            var patrol = Patrol(hunt);
            Assert.AreEqual(SpawnDistance, PlaneDistance(patrol, hero), 2f, "The patrol spawns its distance from the start.");
            Assert.IsTrue(Scout(patrol).Unaware, "A patrol flies unaware of the hero.");
            Assert.AreEqual(HuntReading.Searching, Progress().Hunt, "The countdown reads the search.");
            Assert.IsEmpty(_objectives.Finds, "A patrol is no find, so no edge pointer gives it away.");

            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position + GamePlane.Right * 10f);
            yield return null;
            yield return null;
            Assert.That(hunt.SpottedFill, Is.GreaterThan(0f).And.LessThan(1f), "Sight fills the meter before it alarms.");
            Assert.AreEqual(HuntReading.Spotted, Progress().Hunt, "The countdown reads the spotted meter.");
            Assert.AreEqual(hunt.SpottedFill, Progress().SpottedFill, 1e-4f);
            Assert.IsTrue(Scout(patrol).Unaware, "A patrol that sees the hero still holds fire.");
            Assert.IsTrue(Marker(patrol).Pulsing, "Its marker pulses while it sees the hero.");

            yield return WaitSeconds(() => hunt.Alarmed, 3f);
            Assert.IsTrue(hunt.Alarmed, "A full meter is the alarm.");
            Assert.IsTrue(director.Phase.InOpeningLull, "The opening lull holds through the gap.");
            Assert.AreEqual(HuntReading.Coming, Progress().Hunt);
            Assert.IsFalse(Scout(patrol).Unaware, "The alarm wakes the patrol.");
            Assert.AreSame(hero, Flight(patrol).context.Senses.Target, "The alarm hands the patrol the hero.");
            Assert.IsTrue(Flight(patrol).context.Senses.SightLimited, "It still needs sight to fight the hero.");
            Assert.IsFalse(Pilot(patrol).Steered, "The alarm hands the patrol back to its brain.");
            Assert.IsFalse(Marker(patrol).Pulsing, "The alarm stops the pulse.");

            yield return WaitSeconds(() => hunt.Released && director.Phase.Index == 0 && !director.Phase.InLull, 3f);
            Assert.IsFalse(director.Phase.InLull, "Phase one opens when the gap ends.");
            Assert.AreEqual(0, director.Phase.Index, "The hunt adds no sector phase.");
            Assert.AreEqual(HuntReading.None, Progress().Hunt);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {patrol.name}", $"alarm {SectorIndex} Patrol {patrol.name}" },
                _beats);

            yield return sector.Teardown();
            yield return null;
            Assert.IsFalse(patrol, "Teardown despawns the patrols.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator KillingAPatrolThatSeesTheHero_LeavesTheMeterToDrain_AndTheSearchClockEndsTheHunt()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 50f, searchSeconds: 8f, spotFillSeconds: 2f, spotDrainSeconds: 4f,
                hitFill: 0f, alarmGraceSeconds: 30f);
            yield return Build(hunt, hero);
            yield return null;
            yield return null;
            var patrol = Patrol(hunt);
            var name = patrol.name;
            var marker = Marker(patrol);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {name}" }, _beats, "A patrol in sight has seen the hero.");
            Assert.IsTrue(marker.Pulsing);

            yield return WaitSeconds(() => hunt.SpottedFill > .35f, 3f);
            Assert.IsFalse(hunt.Alarmed);
            var filled = hunt.SpottedFill;

            patrol.Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, hero.Id, 0f, Vector3.zero, patrol.transform.position));
            yield return null;
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {name}", $"silenced {SectorIndex} {name}" }, _beats);
            Assert.IsEmpty(hunt.Spawned, "A dead patrol is despawned.");
            Assert.IsFalse(marker.Pulsing, "The dead patrol stops pulsing.");
            Assert.Greater(hunt.SpottedFill, .2f, "Killing the patrol leaves the meter to drain.");
            Assert.Less(hunt.SpottedFill, filled);

            yield return WaitSeconds(() => hunt.Alarmed, 10f);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {name}", $"silenced {SectorIndex} {name}", $"alarm {SectorIndex} SearchClock none" },
                _beats, "The meter never fills. The search clock sounds the alarm.");
            Assert.IsFalse(hunt.Released, "The search-clock alarm gets the same gap.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator AnAsteroidBetween_HidesTheHero_UntilItIsGone()
        {
            var hero = SpawnHero();
            var rock = Track(new GameObject("Rock"));
            rock.layer = 8;
            rock.AddComponent<SphereCollider>().radius = 15f;
            Physics.SyncTransforms();
            var hunt = NewHunt(sightRadius: 50f, searchSeconds: 60f);
            yield return Build(hunt, hero);
            yield return WaitSeconds(() => false, .5f);
            Assert.IsEmpty(_beats, "A patrol sees no hero behind a rock.");

            Object.DestroyImmediate(rock);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {Patrol(hunt).name}" }, _beats);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator AHeroBehindThePatrol_IsUnseenBeyondCloseSight_AndSeenInsideIt()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 50f, searchSeconds: 60f, spawnDistance: 80f, coneDegrees: 90f,
                closeSightRadius: 12f, spotFillSeconds: 30f);
            yield return Build(hunt, hero);
            yield return null;
            yield return null;
            var patrol = Patrol(hunt);
            Assert.Greater(PlaneDistance(patrol, hero), 50f, "The patrol spawns out of sight.");
            Assert.IsEmpty(_beats);

            Face(patrol, GamePlane.Forward);
            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position - GamePlane.Forward * 20f);
            hunt.Tick(Time.time);
            Assert.IsEmpty(_beats, "Behind the cone, and outside the close radius, the patrol does not see the hero.");
            Assert.AreEqual(0f, hunt.SpottedFill);

            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position - GamePlane.Forward * 6f);
            hunt.Tick(Time.time + .05f);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {patrol.name}" }, _beats,
                "Inside the close radius the patrol sees the hero in every direction.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator SightBreak_DrainsTheMeter_AndDoesNotAlarm()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 20f, searchSeconds: 30f, closeSightRadius: 0f, spotFillSeconds: .6f,
                spotDrainSeconds: .6f, alarmGraceSeconds: 10f, routeSpeed: 0f);
            yield return Build(hunt, hero);
            yield return null;
            yield return null;
            var patrol = Patrol(hunt);

            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position + GamePlane.Right * 10f);
            yield return WaitSeconds(() => hunt.SpottedFill > .45f, 3f);
            Assert.IsFalse(hunt.Alarmed, "A part-filled meter is not the alarm.");
            var filled = hunt.SpottedFill;

            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position + GamePlane.Right * 80f);
            yield return WaitSeconds(() => hunt.SpottedFill < .15f, 3f);
            Assert.Less(hunt.SpottedFill, filled, "Breaking sight drains the meter.");
            Assert.IsFalse(hunt.Alarmed);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {patrol.name}" }, _beats);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator AHitAddsItsShare_AndAFullShareAlarmsOnOneHit()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 5f, searchSeconds: 60f, hitFill: .5f);
            yield return Build(hunt, hero);
            yield return null;
            var patrol = Patrol(hunt);
            Assert.IsEmpty(_beats);

            var hit = new DamageInfo(1f, DamageKind.Laser, hero.Id, 0f, Vector3.zero, patrol.transform.position);
            patrol.Damage.TakeDamage(hit);
            Assert.AreEqual(.5f, hunt.SpottedFill, 1e-4f, "A hero hit adds its share of the meter.");
            Assert.IsFalse(hunt.Alarmed);
            Assert.IsEmpty(_beats, "A hit out of sight does not count as seeing.");

            patrol.Damage.TakeDamage(hit);
            Assert.AreEqual(1f, hunt.SpottedFill, 1e-4f);
            Assert.IsTrue(hunt.Alarmed);
            Assert.AreEqual(new[] { $"alarm {SectorIndex} Patrol {patrol.name}" }, _beats);

            _beats.Clear();
            var full = NewHunt(sightRadius: 5f, searchSeconds: 60f, hitFill: 1f);
            yield return Build(full, hero);
            yield return null;
            var other = Patrol(full);
            other.Damage.TakeDamage(new DamageInfo(1f, DamageKind.Laser, hero.Id, 0f, Vector3.zero, other.transform.position));
            Assert.IsTrue(full.Alarmed, "A full share alarms on one hit.");
            Assert.AreEqual(new[] { $"alarm {SectorIndex} Patrol {other.name}" }, _beats);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AHitWithNoShare_LeavesThePatrolOnItsRoute()
        {
            const float pass = 25f;
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 5f, searchSeconds: 60f, closeSightRadius: 5f, hitFill: 0f,
                searchRadius: 5f, arrivalRadius: 8f, routeStartPass: pass);
            yield return Build(hunt, hero);
            yield return null;
            var patrol = Patrol(hunt);
            var next = PatrolRoute.Waypoints(Vector2.zero, Vector2.zero, PlaneOf(patrol), pass)[0];

            patrol.Damage.TakeDamage(new DamageInfo(1f, DamageKind.Laser, hero.Id, 0f, Vector3.zero, patrol.transform.position));
            Assert.AreEqual(0f, hunt.SpottedFill, "A hit with no share leaves the meter empty.");
            yield return WaitSeconds(() => Distance(patrol, next) < 10f, 15f);
            Assert.Less(Distance(patrol, next), 10f, "It flies on to its next waypoint, not at the hero who hit it.");
            Assert.IsEmpty(_beats);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator AnUnawarePatrolFarOut_FliesItsRouteIntoSightOfAStillHero()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 50f, searchSeconds: 60f, spawnDistance: 120f);
            yield return Build(hunt, hero);
            yield return null;
            yield return null;
            Assert.IsEmpty(_beats, "The patrol spawns out of sight.");

            yield return WaitSeconds(() => _beats.Count > 0, 15f);
            var patrol = Patrol(hunt);
            Assert.AreEqual(new[] { $"spotted {SectorIndex} {patrol.name}" }, _beats,
                "The route brings the patrol into sight of the start.");
            Assert.IsTrue(Scout(patrol).Unaware, "It holds fire while it chases.");
            var gap = PlaneDistance(patrol, hero);
            yield return WaitSeconds(() => PlaneDistance(patrol, hero) < gap - 4f, 8f);
            Assert.Less(PlaneDistance(patrol, hero), gap, "Seeing the hero pulls the patrol off its route.");
            Assert.IsTrue(Pilot(patrol).Steered);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator APatrolThatSeesTheHero_LeavesItsRoute_EachTime_AndOneThatNeverSawStays()
        {
            const float arrival = 15f;
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 50f, searchSeconds: 60f, spawnDistance: 150f, patrols: 2,
                coneDegrees: 360f, closeSightRadius: 0f, spotFillSeconds: 25f, spotDrainSeconds: 10000f,
                routeSpeed: 10f, seekSpeed: 18f, arrivalRadius: arrival);
            yield return Build(hunt, hero);
            yield return null;
            Assert.AreEqual(2, hunt.Spawned.Count);
            var seen = hunt.Spawned[0];
            var other = hunt.Spawned[1];
            seen.name = "Seen";
            other.name = "Other";

            MoveShip(seen, GamePlane.PlanePointToWorld(new Vector2(0f, 40f)));
            Face(seen, GamePlane.Forward);
            MoveShip(other, GamePlane.PlanePointToWorld(new Vector2(260f, 0f)));
            Face(other, GamePlane.Right);
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(new Vector2(0f, 78f)));
            var otherStart = other.transform.position;
            yield return null;
            yield return null;

            Assert.AreEqual(new[] { $"spotted {SectorIndex} Seen" }, _beats, "Only the patrol that sees the hero leaves its route.");
            Assert.Greater(WedgeColor(seen).a, WedgeColor(other).a, "Its sight wedge stands out from one on a route.");
            Assert.IsTrue(Scout(seen).Unaware, "A chasing patrol holds fire.");
            Assert.IsTrue(Scout(other).Unaware, "A patrol on its route holds fire.");

            var gap = PlaneDistance(seen, hero);
            yield return WaitSeconds(() => PlaneDistance(seen, hero) < 18f, 10f);
            Assert.Less(PlaneDistance(seen, hero), 18f, "The patrol that sees the hero closes in.");
            Assert.Less(PlaneDistance(seen, hero), gap, "It leaves the route toward the hero.");
            Assert.Greater(PlaneDistance(other, hero), 180f, "The patrol that never saw does not chase.");
            Assert.Greater(Vector3.Distance(other.transform.position, otherStart), 4f, "It keeps flying its route.");
            Assert.AreEqual(1, _beats.Count);

            var lastSeen = PlaneOf(hero);
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(new Vector2(-400f, 78f)));
            yield return WaitSeconds(() => Distance(seen, lastSeen) <= arrival, 6f);
            Assert.LessOrEqual(Distance(seen, lastSeen), arrival, "test premise: it searches from the last-seen point");
            var outward = (PlaneOf(seen) - lastSeen).normalized;
            // Outside the search circle, so only a chase can close on it.
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(PlaneOf(seen) + outward * 45f));
            yield return WaitSeconds(() => PlaneDistance(seen, hero) < 20f, 12f);
            Assert.Less(PlaneDistance(seen, hero), 20f, "Seeing the hero again while it searches restarts the chase.");
            Assert.Greater(_beats.Count, 1, "Finding the hero again spots it again.");
            Assert.That(_beats, Is.All.EqualTo($"spotted {SectorIndex} Seen"), "The other patrol never leaves its route.");
            Assert.IsFalse(hunt.Alarmed);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AfterSightBreaks_ItSteersToTheFrozenLastSeenPoint()
        {
            var hero = SpawnHero();
            var hunt = SeekingHunt();
            yield return Build(hunt, hero);
            yield return null;
            var patrol = Patrol(hunt);
            var seenAt = new Vector2(0f, 0f);
            yield return SpotThenHide(hunt, hero, patrol, seenAt, Vector2.zero, 48f);

            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(new Vector2(-400f, -220f)));
            DriveHero(hero, Vector2.zero);
            yield return null;
            Assert.Greater(WedgeColor(patrol).g, .5f, "The wedge is amber while it chases without sight.");
            Assert.That(WedgeColor(patrol).a, Is.GreaterThan(.4f).And.LessThan(.6f));

            var before = PlaneOf(patrol);
            var toSeen = _lastSeen - before;
            yield return WaitSeconds(() => Vector2.Distance(PlaneOf(patrol), before) > 8f, 4f);
            var moved = PlaneOf(patrol) - before;
            Assert.Greater(moved.magnitude, 8f, "It keeps steering after sight breaks.");
            Assert.Greater(Vector2.Dot(moved.normalized, toSeen.normalized), .75f,
                "It steers to the frozen last-seen point.");
            Assert.Less(Vector2.Dot(moved.normalized, (PlaneOf(hero) - before).normalized), .35f,
                "Moving the hero afterwards does not move the point.");
            Assert.IsTrue(Scout(patrol).Unaware, "It holds fire while it chases blind.");
            Assert.IsFalse(hunt.Alarmed);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator WhenTheMeterDrains_ItReturnsToTheNearestWaypoint()
        {
            const float pass = 25f;
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 40f, searchSeconds: 40f, spawnDistance: 100f, coneDegrees: 360f,
                closeSightRadius: 0f, spotFillSeconds: .5f, spotDrainSeconds: 1.5f, routeSpeed: 20f, seekSpeed: 0f,
                arrivalRadius: 12f, routeStartPass: pass);
            yield return Build(hunt, hero);
            yield return null;
            var patrol = Patrol(hunt);
            var route = PatrolRoute.Waypoints(Vector2.zero, Vector2.zero, PlaneOf(patrol), pass);

            Face(patrol, GamePlane.Right);
            ShipTestFactory.MoveKinematicShip(hero, patrol.transform.position + GamePlane.Right * 16f);
            yield return WaitSeconds(() => hunt.SpottedFill > .6f, 3f);
            Assert.Greater(hunt.SpottedFill, .6f, "Sight fills the meter before the break.");
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(new Vector2(0f, 400f)));
            var along = (route[1] - route[2]).normalized;
            var side = new Vector2(-along.y, along.x);
            var far = route[2] + side * 90f;
            MoveShip(patrol, GamePlane.PlanePointToWorld(far));
            var nearest = NearestWaypoint(route, far);
            Assert.Greater(SecondNearest(route, far), Vector2.Distance(far, nearest) + 25f,
                "The stand-off has one clear nearest waypoint.");

            yield return WaitSeconds(() => hunt.SpottedFill <= 0f, 5f);
            Assert.AreEqual(0f, hunt.SpottedFill, 1e-3f);
            Assert.IsFalse(hunt.Alarmed);
            Assert.IsTrue(Scout(patrol).Unaware, "An empty meter sends it home still holding fire.");
            var before = PlaneOf(patrol);
            yield return WaitSeconds(() => Vector2.Distance(PlaneOf(patrol), before) > 12f, 8f);
            var moved = PlaneOf(patrol) - before;
            Assert.Greater(moved.magnitude, 12f);
            Assert.Greater(Vector2.Dot(moved.normalized, (nearest - before).normalized), .8f,
                "It heads for the nearest waypoint on its route.");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AnAsteroidInTheWay_StopsNeitherTheChase_NorTheSearchPastTheLastSeenPoint()
        {
            // Twice the radius: circling the last-seen point never turns round the search center.
            const float follow = 50f;
            const float radius = 25f;
            var hero = SpawnHero();
            var hunt = SeekingHunt(followDistance: follow, searchRadius: radius);
            var rocks = new PlacedRock();
            yield return Build(hunt, hero, rocks);
            yield return null;
            var patrol = Patrol(hunt);
            yield return SpotThenHide(hunt, hero, patrol, new Vector2(70f, 0f), new Vector2(14f, 0f), 20f);
            Assert.Greater(_headingSpeed, 1f, "The break keeps the hero's planar speed.");
            PlaceRock(rocks, Vector2.zero, 8f);
            MoveShip(patrol, GamePlane.PlanePointToWorld(new Vector2(-80f, 0f)));

            yield return WaitSeconds(() => Distance(patrol, _lastSeen) < 16f, 22f);
            Assert.Less(Distance(patrol, _lastSeen), 18f, "It reaches the last-seen point with an asteroid in the way.");

            var center = _lastSeen + _heading * follow;
            yield return WaitSeconds(() => Mathf.Abs(Distance(patrol, center) - radius) < 8f
                && Vector2.Dot(PlaneOf(patrol) - _lastSeen, _heading) > follow * .5f, 18f);
            var bearing = BearingDegrees(PlaneOf(patrol) - center);
            var rockBearing = (bearing + 75f) * Mathf.Deg2Rad;
            PlaceRock(rocks, center + new Vector2(Mathf.Cos(rockBearing), Mathf.Sin(rockBearing)) * (radius - 1f), 4f);

            var advanced = 0f;
            yield return WaitSeconds(() =>
            {
                var now = BearingDegrees(PlaneOf(patrol) - center);
                advanced += Mathf.DeltaAngle(bearing, now);
                bearing = now;
                return advanced > 105f;
            }, 18f);
            Assert.Greater(advanced, 105f, "It circles ahead of the last-seen point, past an asteroid on the circle.");
            Assert.IsTrue(Scout(patrol).Unaware, "It holds fire through the chase and the search.");
            Assert.IsFalse(hunt.Alarmed);
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator OpeningHunt_ShowsNoCountdown_ThenThePickClosingBringsTheWaves()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(sightRadius: 20f, searchSeconds: 0f, patrols: 0, alarmGraceSeconds: .5f,
                holdsForModPick: true);
            var (sector, director) = NewPhasedSector(hunt, hero);

            yield return sector.Setup();
            yield return WaitSeconds(() => false, .3f);
            Assert.IsEmpty(hunt.Spawned, "Sector 1 flies no patrol.");
            Assert.IsFalse(hunt.Alarmed, "With no search clock, nothing sounds before the pick.");
            Assert.IsTrue(director.Phase.InOpeningLull, "No wave opens before the pick.");
            Assert.AreEqual(HuntReading.Held, Progress().Hunt, "The band shows no countdown before the pick.");

            hunt.PickClosed();
            yield return null;
            Assert.AreEqual(new[] { $"alarm {SectorIndex} {HuntAlarmReason.PickClosed} none" }, _beats);
            Assert.AreEqual(HuntReading.Coming, Progress().Hunt, "The alarm shows the waves incoming.");

            yield return WaitSeconds(() => hunt.Released && !director.Phase.InLull, 3f);
            Assert.IsTrue(hunt.Released);
            Assert.IsFalse(director.Phase.InLull, "Phase one opens when the gap ends.");

            yield return sector.Teardown();
        }

        private Ship SpawnHero()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            // After the alarm the patrols hunt this hero by sight, so its kinematics must read.
            hero.Movement.Initialize(null, () => hero.KinematicsPoller.Kinematics, null, null, hero.Status);
            return hero;
        }

        private SectorHunt SeekingHunt(float followDistance = 30f, float searchRadius = 25f) =>
            NewHunt(sightRadius: 60f, searchSeconds: 120f, spawnDistance: 140f, coneDegrees: 360f,
                closeSightRadius: 0f, spotFillSeconds: 1f, spotDrainSeconds: 10000f, routeSpeed: 0f, seekSpeed: 18f,
                followDistance: followDistance, searchRadius: searchRadius, arrivalRadius: 12f);

        private SectorHunt NewHunt(float sightRadius, float searchSeconds,
            float spawnDistance = SpawnDistance, int patrols = 1, float coneDegrees = 360f,
            float closeSightRadius = 12f, float spotFillSeconds = 30f, float spotDrainSeconds = 3f,
            float hitFill = .5f, float alarmGraceSeconds = 0f, float routeSpeed = 8f, float seekSpeed = 14f,
            float followDistance = 30f, float searchRadius = 25f, float arrivalRadius = 15f, float routeStartPass = 25f,
            bool holdsForModPick = false)
        {
            var feel = Track(ScriptableObject.CreateInstance<HuntFeelProfile>());
            feel.sightRadius = sightRadius;
            feel.coneDegrees = coneDegrees;
            feel.closeSightRadius = closeSightRadius;
            feel.spotFillSeconds = spotFillSeconds;
            feel.spotDrainSeconds = spotDrainSeconds;
            feel.hitFill = hitFill;
            feel.alarmGraceSeconds = alarmGraceSeconds;
            feel.routeSpeed = routeSpeed;
            feel.seekSpeed = seekSpeed;
            feel.followDistance = followDistance;
            feel.searchRadius = searchRadius;
            feel.arrivalRadius = arrivalRadius;
            feel.routeStartPass = routeStartPass;
            var hunt = Track(new GameObject("Hunt")).AddComponent<SectorHunt>();
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var ship = TestAssets.LoadCrimsonPrefab();
            var kit = TestAssets.Load<WeaponComponent>(PatrolKitPath);
            var pilot = TestAssets.Load<AIFlight>(PatrolPilotPath);
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = pilot };
            faction.minion = new FactionMinion
            {
                ship = ship,
                kit = kit,
                pilot = pilot,
            };
            faction.elite = new FactionElite { ship = ship };
            _faction = faction;
            var sectorFaction = Track(new GameObject("Faction")).AddComponent<SectorFaction>();
            sectorFaction.Bind(faction);
            var wedge = TestAssets.Load<Material>("Assets/Visuals/Ui/Minimap/UI_Minimap_Enemy.mat");
            hunt.Configure(feel, sectorFaction, spawnDistance, wedge, patrols, searchSeconds, holdsForModPick);
            hunt.PatrolSpotted += (sector, patrol) => _beats.Add($"spotted {sector} {patrol.name}");
            hunt.PatrolSilenced += (sector, patrol) => _beats.Add($"silenced {sector} {patrol.name}");
            hunt.AlarmRaised += (sector, reason, caller) =>
                _beats.Add($"alarm {sector} {reason} {(caller ? caller.name : "none")}");
            return hunt;
        }

        private (Sector sector, WaveDirector director) NewPhasedSector(SectorHunt hunt, Ship hero)
        {
            var sectorGO = Track(new GameObject("HuntedSector"));
            hunt.transform.SetParent(sectorGO.transform, false);
            var director = Child(sectorGO, "WaveDirector").AddComponent<WaveDirector>();
            director.Configure(new[] { new SectorPhase { seconds = 30f } }, openingLullSeconds: 5f, hunt: hunt,
                faction: sectorGO.AddComponent<SectorFaction>());
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, NewZone(sectorGO, "Zone"), NewZone(sectorGO, "Beacon"), hunt: hunt);
            var sector = sectorGO.AddComponent<Sector>();
            sector.SetManifest(null, new SectorSpawner[] { director, hunt }, new SectorModule[] { spine });
            sector.Initialize(_unitService, _objectives, true, default, hero,
                TestAssets.ScratchDealt(_faction, sector, SectorIndex));
            return (sector, director);
        }

        private IEnumerator Build(SectorHunt hunt, Ship hero, IObstacleField field = null)
        {
            var sector = Track(new GameObject("Sector")).AddComponent<Sector>();
            return hunt.Build(new SectorBuildContext(_unitService, _objectives, true, sector, default, field: field,
                hero: hero, dealt: TestAssets.Dealt("shoal", SectorIndex).Restaged(sector)));
        }

        private static Ship Patrol(SectorHunt hunt)
        {
            Assert.AreEqual(1, hunt.Spawned.Count, "The hunt spawns its patrol on its first tick.");
            return hunt.Spawned[0];
        }

        private static Scout Scout(Ship patrol) => Flight(patrol).Scout;

        private static AIFlight Flight(Ship patrol) => (AIFlight)patrol.Flight;

        private static Pilot Pilot(Ship patrol) => (Pilot)Flight(patrol).Brain;

        private static MinimapShipMarker Marker(Ship patrol)
        {
            var marker = patrol.GetComponentInChildren<MinimapShipMarker>(true);
            Assert.IsTrue(marker, "The patrol ship carries a minimap marker.");
            return marker;
        }

        private SectorPhaseProgress Progress() => _objectives.SpineTracker.PhaseProgress.Value;

        private static void Face(Ship ship, Vector3 heading)
        {
            var rotation = GamePlane.PlanePose(GamePlane.Normal, heading);
            ship.transform.rotation = rotation;
            ship.Body.rotation = rotation;
            ship.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static float PlaneDistance(Ship a, Ship b) => Vector2.Distance(PlaneOf(a), PlaneOf(b));

        private static Vector2 PlaneOf(Ship ship) => GamePlane.WorldPointToPlane(ship.transform.position);

        private static float Distance(Ship ship, Vector2 plane) => Vector2.Distance(PlaneOf(ship), plane);

        private static float BearingDegrees(Vector2 offset) => Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;

        private static void MoveShip(Ship ship, Vector3 position)
        {
            ship.transform.position = position;
            ship.Body.position = position;
            ship.Body.linearVelocity = Vector3.zero;
            ship.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            ship.KinematicsPoller.Poll();
        }

        private static void DriveHero(Ship hero, Vector2 planar)
        {
            hero.Body.isKinematic = planar == Vector2.zero;
            hero.Body.useGravity = false;
            hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(planar);
            if (planar != Vector2.zero)
                hero.Body.constraints |= RigidbodyConstraints.FreezeRotation | GamePlane.PositionConstraint;
        }

        private static Color WedgeColor(Ship patrol)
        {
            var wedge = patrol.GetComponentInChildren<PatrolSightWedge>();
            Assert.IsTrue(wedge, "The patrol carries a sight wedge.");
            return wedge.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_Color");
        }

        private static Vector2 NearestWaypoint(Vector2[] route, Vector2 here)
        {
            var best = route[0];
            var bestDist = float.PositiveInfinity;
            foreach (var point in route)
            {
                var dist = (point - here).sqrMagnitude;
                if (dist >= bestDist) continue;
                bestDist = dist;
                best = point;
            }
            return best;
        }

        private static float SecondNearest(Vector2[] route, Vector2 here)
        {
            var best = float.PositiveInfinity;
            var second = float.PositiveInfinity;
            foreach (var point in route)
            {
                var dist = Vector2.Distance(here, point);
                if (dist < best)
                {
                    second = best;
                    best = dist;
                }
                else if (dist < second)
                    second = dist;
            }
            return second;
        }

        private void PlaceRock(PlacedRock rocks, Vector2 plane, float radius)
        {
            var rock = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            rock.name = "Rock";
            rock.layer = 8;
            rock.transform.localScale = Vector3.one * (radius * 2f);
            rock.transform.position = GamePlane.PlanePointToWorld(plane);
            Physics.SyncTransforms();
            rocks.Collider = rock.GetComponent<Collider>();
            rocks.Radius = radius;
        }

        private Vector2 _lastSeen;
        private Vector2 _heading;
        private float _headingSpeed;

        private IEnumerator SpotThenHide(SectorHunt hunt, Ship hero, Ship patrol, Vector2 heroAt, Vector2 velocity,
            float standoff)
        {
            MoveShip(patrol, GamePlane.PlanePointToWorld(heroAt - new Vector2(standoff, 0f)));
            Face(patrol, GamePlane.Right);
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(heroAt));
            DriveHero(hero, velocity);
            yield return null;
            yield return null;
            Assert.IsNotEmpty(_beats, "The patrol sees the hero.");
            _lastSeen = PlaneOf(hero);
            var hidden = heroAt + new Vector2(0f, 340f);
            ShipTestFactory.MoveKinematicShip(hero, GamePlane.PlanePointToWorld(hidden));
            DriveHero(hero, velocity);
            yield return null;
            var planar = GamePlane.WorldDirToPlane(hero.Body.linearVelocity);
            _headingSpeed = planar.magnitude;
            _heading = _headingSpeed > 0f ? planar / _headingSpeed : Vector2.zero;
        }

        private sealed class PlacedRock : IObstacleField
        {
            public Collider Collider;
            public float Radius;

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer)
            {
                if (!Collider || buffer == null || buffer.Length == 0) return 0;
                var plane = GamePlane.WorldPointToPlane(Collider.transform.position);
                if (Mathf.Abs(plane.x - centerPlane.x) > halfExtent || Mathf.Abs(plane.y - centerPlane.y) > halfExtent)
                    return 0;
                buffer[0] = new DetectedObstacle(Collider.transform.position, Radius, Collider);
                return 1;
            }

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) =>
                Collider && Vector2.Distance(GamePlane.WorldPointToPlane(Collider.transform.position), centerPlane) <= radius + Radius;
        }

        private GameObject Child(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private ExtractionZone NewZone(GameObject sector, string name)
        {
            var zone = Child(sector, name);
            var collider = zone.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 4f;
            return zone.AddComponent<ExtractionZone>();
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
