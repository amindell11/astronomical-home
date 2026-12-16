#if UNITY_EDITOR
using System.Collections;
using AI;
using AI.Jobs.Search;
using AI.Pilots;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Mods;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Tactics
{
    /// <summary>A concealed target is pressed along its last heading, swept at inspection distance, then wandered from with no recall until it shows.</summary>
    [Category("AI")]
    public class ConcealmentSearchPlayModeTests : PlayModeWorldFixture
    {
        private const string SearchPath = "Assets/Settings/AI/SearchSettings.asset";
        private const string LieInWaitPath = "Assets/Settings/Ships/Passives/LieInWait.asset";
        private const float PressWindow = 1.5f;
        private const float WanderRadius = 120f;
        private const float CutSpeed = 8f;

        private GameObject root;
        private UnitService units;
        private GameObject rock;
        private SearchSettings search;
        private SearchSettings shortSearch;

        public override void SetUp()
        {
            base.SetUp();
            root = new GameObject("SearchUnits");
            units = root.AddComponent<UnitService>();
            ShipServices.Compose(units, root.transform, presentationEnabled: false);
            search = TestAssets.Load<SearchSettings>(SearchPath);
            Assert.That(search, Is.Not.Null, SearchPath);
        }

        public override void TearDown()
        {
            if (units) units.Clear();
            if (root) Object.DestroyImmediate(root);
            if (rock) Object.DestroyImmediate(rock);
            if (shortSearch) Object.DestroyImmediate(shortSearch);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator AVeilMinion_PressesAlongTheNightshadesLastHeading_InsteadOfBackingOff()
        {
            var hero = Hero("Nightshade", kinematic: false);
            var enemy = Minion("Veil", 7f);
            var flight = FlightOf(enemy);
            var pilot = PilotOf(flight);
            flight.HuntBySight(hero);
            yield return UntilAcquired(flight, hero);

            var velocity = Vector2.right * CutSpeed;

            Coast(hero, velocity);
            var seen = GamePlane.WorldPointToPlane(hero.transform.position);
            hero.Movement.Drive(new FlightInput { keystone = 1f });
            var started = false;
            for (var step = 0; step < 2; step++)
            {
                Coast(hero, velocity);
                yield return new WaitForFixedUpdate();
                if (pilot.Search is { Active: true })
                {
                    started = true;
                    break;
                }
            }

            Assert.That(hero.Lock.IsConcealed, Is.True, "the Nightshade concealed");
            Assert.That(started, Is.True, "the search starts within two steps of concealment");
            Assert.That(float.IsNaN(flight.Navigator.enemyYaw), Is.True, "the search holds no enemy");
            var expectedPress = seen + velocity * search.pressLeadSeconds;
            Assert.That(Vector2.Distance(pilot.Search.PressPoint, expectedPress), Is.LessThan(0.5f),
                "the press leads the Nightshade's last heading");

            var opening = Vector2.Distance(enemy.Kinematics.pos, pilot.Search.PressPoint);
            var closest = opening;
            var steps = Mathf.CeilToInt(PressWindow / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
            {
                Coast(hero, velocity);
                yield return new WaitForFixedUpdate();
                Assert.That(flight.Gunner.HasTarget, Is.False, "guns stay cold through the press");
                var toPress = Vector2.Distance(enemy.Kinematics.pos, pilot.Search.PressPoint);
                Assert.That(toPress, Is.LessThanOrEqualTo(opening + 1.5f), "it never backs away from the Nightshade's course");
                closest = Mathf.Min(closest, toPress);
            }

            Assert.That(closest, Is.LessThan(opening - 4f), "it presses down the Nightshade's course");
        }

        [UnityTest]
        public IEnumerator AShoalMinion_SweepsPastALieInWaitHide_WithoutParking()
        {
            var (hero, enemy, flight, pilot) = LieInWaitFight("Shoal", 20f);
            yield return UntilAcquired(flight, hero);
            yield return UntilConcealed(hero);
            yield return UntilSearch(pilot);

            var press = pilot.Search.PressPoint;
            var sweeping = false;
            var slowestSweep = float.PositiveInfinity;
            var bearingMin = 0f;
            var bearingMax = 0f;
            var bearing = 0f;
            var unwrapped = 0f;
            var haveBearing = false;
            var gunsHot = false;
            var steps = Mathf.CeilToInt((search.giveUpSeconds + 2f) / Time.fixedDeltaTime);
            for (var i = 0; i < steps && !pilot.SearchSpent; i++)
            {
                yield return new WaitForFixedUpdate();
                if (flight.Gunner && flight.Gunner.HasTarget) gunsHot = true;
                var pos = enemy.Kinematics.pos;
                var range = Vector2.Distance(pos, press);
                sweeping |= range <= search.inspectionDistance + search.passArrivalRadius;
                if (!sweeping) continue;
                if (range <= search.inspectionDistance)
                    slowestSweep = Mathf.Min(slowestSweep, enemy.Kinematics.Speed);
                SampleBearing(pos - press, ref haveBearing, ref bearing, ref unwrapped, ref bearingMin, ref bearingMax);
            }

            Assert.That(pilot.SearchSpent, Is.True, "the empty sweep gives up inside its time");
            Assert.That(sweeping, Is.True, "it comes in to the press point");
            Assert.That(slowestSweep, Is.GreaterThan(2f).And.LessThan(float.PositiveInfinity),
                "it flies through the hide, and never parks");
            Assert.That(bearingMax - bearingMin, Is.GreaterThanOrEqualTo(180f),
                "the sweep covers at least a half turn around the press point");
            Assert.That(gunsHot, Is.False, "guns stay cold through the sweep");
        }

        [UnityTest]
        public IEnumerator AfterAnEmptySweep_ThePilotGivesUpAndWanders_WithoutRecallingTheHiddenShip()
        {
            var (hero, _, flight, pilot) = LieInWaitFight("Shoal", 20f);
            GiveUpSoon(pilot);
            yield return UntilAcquired(flight, hero);
            yield return UntilConcealed(hero);
            var lastSeen = hero.Kinematics.pos;
            yield return UntilSpent(pilot);

            Assert.That(pilot.RoamCircling, Is.False, "a concealed target is wandered, never circled");
            Assert.That(Vector2.Distance(pilot.RoamWaypoint, lastSeen), Is.LessThanOrEqualTo(WanderRadius),
                "the wander stays in the dead-target disc around the last-seen point");

            var steps = Mathf.CeilToInt(3f / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(flight.context.Senses.HasTarget, Is.False, "it does not recall the ship that is still hidden");
                Assert.That(hero.Lock.IsConcealed, Is.True, "the Bulwark stays concealed");
            }
        }

        [UnityTest]
        public IEnumerator AHiddenShipThatShows_IsTakenBack_WhereverItIs()
        {
            var (hero, _, flight, pilot) = LieInWaitFight("Shoal", 20f);
            GiveUpSoon(pilot);
            yield return UntilAcquired(flight, hero);
            yield return UntilConcealed(hero);
            yield return UntilSpent(pilot);

            hero.Movement.Drive(new FlightInput { thrust = 1f });
            var acquired = false;
            var steps = Mathf.CeilToInt(1f / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
                if (!flight.context.Senses.HasTarget) continue;
                acquired = true;
                break;
            }

            Assert.That(acquired, Is.True, "the wandering minion takes the revealed ship back within a second");
            Assert.That(pilot.Search is not { Active: true }, "the search ends once the ship shows");
        }

        [UnityTest]
        public IEnumerator AMinionThatArrivesWhileTheHeroHides_Wanders_ThenTakesItOnceItShows()
        {
            var hero = LieInWaitHero();
            yield return UntilConcealed(hero);
            var enemy = Minion("Shoal", 100f);
            var flight = FlightOf(enemy);
            flight.HuntBySight(hero);

            var fastest = 0f;
            for (var i = 0; i < Mathf.CeilToInt(2f / Time.fixedDeltaTime); i++)
            {
                yield return new WaitForFixedUpdate();
                fastest = Mathf.Max(fastest, enemy.Kinematics.Speed);
            }
            Assert.That(flight.context.Senses.HasTarget, Is.False, "it never saw the hidden hero");
            Assert.That(fastest, Is.GreaterThan(2f), "it flies off to wander instead of parking");
            Assert.That(Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos),
                Is.GreaterThan(flight.Scout.sightRange), "test premise: the hero shows out of its sight");

            hero.Movement.Drive(new FlightInput { thrust = 1f });
            for (var i = 0; i < Mathf.CeilToInt(1f / Time.fixedDeltaTime) && !flight.context.Senses.HasTarget; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(flight.context.Senses.Target, Is.EqualTo(hero), "it takes the revealed hero within a second");
        }

        [UnityTest]
        public IEnumerator AfterGivingUpOnOneHiddenShip_AShipItFightsNext_GetsItsOwnSearch()
        {
            var (bulwark, enemy, flight, pilot) = LieInWaitFight("Shoal", 20f);
            GiveUpSoon(pilot);
            yield return UntilAcquired(flight, bulwark);
            yield return UntilConcealed(bulwark);
            yield return UntilSpent(pilot);

            var minionPos = enemy.Kinematics.pos;
            var away = minionPos - bulwark.Kinematics.pos;
            if (away.sqrMagnitude < 1e-6f) away = Vector2.up;
            else away.Normalize();
            var nightshade = Hero("Nightshade", kinematic: true, at: minionPos + away * 10f);
            nightshade.Damage.AlwaysInvulnerable = true;

            var steps = Mathf.CeilToInt(3f / Time.fixedDeltaTime);
            for (var i = 0; i < steps && flight.context.Anchor != nightshade.Id; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(flight.context.Anchor, Is.EqualTo(nightshade.Id), "the minion takes the nearer ship");
            Assert.That(pilot.SearchSpent, Is.False, "fighting a new ship retires the spent search");

            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            for (var step = 0; step < 2 && pilot.Search is not { Active: true }; step++)
                yield return new WaitForFixedUpdate();
            Assert.That(pilot.Search is { Active: true }, "the new hide gets its own press and sweep");
            Assert.That(pilot.Search.Hunted, Is.EqualTo(nightshade.Id), "the new search hunts the Nightshade");
            Assert.That(pilot.Search.GaveUp, Is.False, "the new search is a fresh press, not the spent one");
        }

        private (Ship hero, Ship enemy, AIFlight flight, Pilot pilot) LieInWaitFight(string faction, float distance)
        {
            var hero = LieInWaitHero();
            var enemy = Minion(faction, distance);
            var flight = FlightOf(enemy);
            flight.HuntBySight(hero);
            return (hero, enemy, flight, PilotOf(flight));
        }

        private Ship LieInWaitHero()
        {
            var mods = new LullModStack();
            mods.Add(TestAssets.Load<PassiveMod>(LieInWaitPath));
            var hero = Hero("Bulwark", kinematic: true, mods);
            HeavyRock(hero);
            return hero;
        }

        private void GiveUpSoon(Pilot pilot)
        {
            shortSearch = Object.Instantiate(search);
            shortSearch.giveUpSeconds = 1f;
            pilot.searchSettings = search = shortSearch;
        }

        private Ship Hero(string hull, bool kinematic, LullModStack mods = null, Vector2 at = default)
        {
            var hero = units.SpawnShip(TestAssets.Load<Ship>($"Assets/Prefabs/Ships/{hull}.prefab"), null, 0,
                GamePlane.PlanePointToWorld(at), GamePlane.Rotation, null, mods: mods);
            hero.Body.isKinematic = kinematic;
            return hero;
        }

        private Ship Minion(string faction, float distance)
        {
            var rank = TestAssets.Load<Faction>($"Assets/Settings/Factions/{faction}.asset").Minion;
            var at = Vector2.up * distance;
            return units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at),
                GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized)), null, rank.Loadout);
        }

        private void HeavyRock(Ship hero)
        {
            rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.layer = LayerIds.Asteroid;
            rock.transform.localScale = Vector3.one * 4f;
            rock.transform.position = hero.transform.position + GamePlane.Right * (hero.ShipRadius + 3.5f);
            var body = rock.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = hero.Body.mass * 100f;
            Physics.SyncTransforms();
        }

        private static void Coast(Ship hero, Vector2 planar) =>
            hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(planar);

        private static AIFlight FlightOf(Ship enemy)
        {
            var flight = enemy.Flight as AIFlight;
            Assert.That(flight, Is.Not.Null, "the minion flies an AI pilot");
            return flight;
        }

        private static Pilot PilotOf(AIFlight flight)
        {
            var pilot = flight.Brain as Pilot;
            Assert.That(pilot, Is.Not.Null, "the shipped minion pilot is a Pilot");
            return pilot;
        }

        private static IEnumerator UntilAcquired(AIFlight flight, Ship hero)
        {
            var steps = Mathf.CeilToInt(2f / Time.fixedDeltaTime);
            for (var i = 0; i < steps && (flight.context?.Anchor != hero.Id || !(flight.Gunner && flight.Gunner.HasTarget)); i++)
                yield return new WaitForFixedUpdate();
            Assert.That(flight.context.Anchor, Is.EqualTo(hero.Id), "the minion binds the hero");
            Assert.That(flight.Gunner.HasTarget, Is.True, "and its guns are hot before the conceal");
        }

        private static IEnumerator UntilConcealed(Ship hero)
        {
            var steps = Mathf.CeilToInt(3f / Time.fixedDeltaTime);
            for (var i = 0; i < steps && !hero.Lock.IsConcealed; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(hero.Lock.IsConcealed, Is.True, "held still beside a heavy rock, the Bulwark hides");
        }

        private static IEnumerator UntilSearch(Pilot pilot)
        {
            for (var i = 0; i < 2 && pilot.Search is not { Active: true }; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(pilot.Search is { Active: true }, "the search starts once the hide is on");
        }

        private IEnumerator UntilSpent(Pilot pilot)
        {
            var steps = Mathf.CeilToInt((search.giveUpSeconds + 2f) / Time.fixedDeltaTime);
            for (var i = 0; i < steps && !pilot.SearchSpent; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(pilot.SearchSpent, Is.True, "the empty search gives up");
        }

        private static void SampleBearing(Vector2 offset, ref bool have, ref float previous, ref float unwrapped,
            ref float min, ref float max)
        {
            if (offset.sqrMagnitude < 1e-4f) return;
            var angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            if (!have)
            {
                have = true;
                previous = angle;
                return;
            }

            unwrapped += Mathf.DeltaAngle(previous, angle);
            previous = angle;
            min = Mathf.Min(min, unwrapped);
            max = Mathf.Max(max, unwrapped);
        }
    }
}
#endif
