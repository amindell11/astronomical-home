using System.Collections;
using AI;
using AI.Navigation.MPC;
using AI.Pilots;
using AI.Tactics;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Tactics
{
    /// <summary>A Shoal minion chasing a target past a small arena border stays inside while the border cost is on, and leaves once that cost is zero.</summary>
    [Category("AI")]
    public class BorderCostPlayModeTests : PlayModeWorldFixture
    {
        private const string ShoalPath = "Assets/Settings/Factions/Shoal.asset";
        private const float BorderRadius = 80f;
        private const float InsideStart = 75f;
        private const float TargetRange = 92f;
        private const float OutwardSpeed = 12f;
        private const float WatchSeconds = 8f;
        private const int AcquireSteps = 200;

        private GameObject unitsHost;
        private UnitService units;
        private MpcSettings flown;
        private Temper temper;
        private float meanDistance;
        private int shots;

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("BorderUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
            temper = ScriptableObject.CreateInstance<Temper>();
            temper.breakBehavior = BreakBehavior.None;
            temper.minimumHold = 0f;
        }

        public override void TearDown()
        {
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            if (flown) Object.DestroyImmediate(flown);
            if (temper) Object.DestroyImmediate(temper);
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AShoalMinionChasingPastTheBorder_StaysIn_AndLeavesWhenTheBorderCostIsZero()
        {
            yield return Chase(borderWeight: null);
            Assert.That(meanDistance, Is.LessThan(BorderRadius), "it comes back in and stays");
            Assert.That(shots, Is.GreaterThan(0), "it fires on a target across the border");

            yield return Chase(borderWeight: 0f);
            Assert.That(meanDistance, Is.GreaterThan(BorderRadius), "with no border cost the chase leaves the arena");
        }

        private IEnumerator Chase(float? borderWeight)
        {
            units.Clear();
            var rank = TestAssets.Load<Faction>(ShoalPath).Minion;
            var outward = Vector2.right;
            var enemy = units.SpawnShip(rank.ship, rank.pilot, 1,
                GamePlane.PlanePointToWorld(outward * InsideStart),
                GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(outward)),
                null, rank.Loadout);
            enemy.Damage.AlwaysInvulnerable = true;
            var hero = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(outward * TargetRange), GamePlane.Rotation, null);
            hero.Damage.AlwaysInvulnerable = true;

            var flight = (AIFlight)enemy.Flight;
            var pilot = flight.GetComponent<Pilot>();
            pilot.ReplaceTemper(temper);
            var shape = new OpponentDraw { speedFraction = 0.85f, desiredRange = 10f };
            pilot.Configure(hero, OpponentArchetype.Aggressor, in shape, jukeSeed: 0, Vector2.zero, BorderRadius);

            if (flown) Object.DestroyImmediate(flown);
            flown = Object.Instantiate(flight.Navigator.mpcSettings);
            if (borderWeight.HasValue) flown.wBorder = borderWeight.Value;
            flight.Navigator.mpcSettings = flown;
            flight.Navigator.ResetState();

            for (var step = 0; flight.context.Senses.Target != hero; step++)
            {
                Assert.Less(step, AcquireSteps, "the minion takes its target");
                Hold(hero);
                yield return new WaitForFixedUpdate();
            }

            enemy.Body.linearVelocity = GamePlane.PlaneDirToWorld(outward) * OutwardSpeed;
            var distances = 0f;
            var steps = 0;
            shots = 0;
            enemy.Weapons.Fired += _ => shots++;
            for (var t = 0f; t < WatchSeconds; t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                distances += enemy.Kinematics.pos.magnitude;
                steps++;
            }
            meanDistance = distances / steps;
        }

        private static void Hold(Ship hero)
        {
            hero.Body.linearVelocity = Vector3.zero;
            hero.transform.position = GamePlane.PlanePointToWorld(Vector2.right * TargetRange);
        }
    }
}
