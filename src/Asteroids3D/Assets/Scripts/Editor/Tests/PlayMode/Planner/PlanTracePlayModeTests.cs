#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AI;
using AI.Navigation.MPC;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Projectiles;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Planner
{
    [Category("MPC")]
    public class PlanTracePlayModeTests : PlayModeWorldFixture
    {
        private const float FightSeconds = 8f;
        private const float WarmupSeconds = 2f;
        private const float HeroSpeed = 8f;
        private const float CircleTurnRate = 30f * Mathf.Deg2Rad;
        private const float ComparisonHorizon = 1f;
        private const int MinimumSamples = 20;
        private static readonly float[] Horizons = { 0.5f, ComparisonHorizon, 2f };

        private GameObject unitsHost;
        private UnitService units;
        private ProjectileService fightProjectiles;

        private readonly struct Prediction
        {
            public readonly double At;
            public readonly State Own;
            public readonly State? Target;
            public readonly Vector2 OwnBaseline, TargetBaseline;

            public Prediction(double at, State own, State? target, Vector2 ownBaseline, Vector2 targetBaseline)
                => (At, Own, Target, OwnBaseline, TargetBaseline) = (at, own, target, ownBaseline, targetBaseline);
        }

        private struct ErrorTotals
        {
            public int Count, TargetCount;
            public double OwnPosition, OwnHeading, TargetPosition, TargetHeading, OwnBaseline, TargetBaseline;
        }

        [TearDown]
        public override void TearDown()
        {
            ClearFight();
            base.TearDown();
        }

        [UnityTest]
        [Category("Slow")]
        [Description("Catches live minion plans that fail to improve on holding velocity for one second.")]
        public IEnumerator MinionPlans_BeatConstantVelocityAtOneSecond()
        {
            var rows = new List<(string Faction, string Behavior, float Horizon, ErrorTotals Errors)>();
            var factions = TestAssets.TrialRun().Sectors.Select(sector => sector.Faction).Distinct();
            foreach (var faction in factions)
            {
                foreach (var behavior in new[] { "circle", "straight", "coast" })
                {
                    var totals = new ErrorTotals[Horizons.Length];
                    yield return TraceFight(faction.Minion, behavior, totals);
                    for (var h = 0; h < Horizons.Length; h++)
                    {
                        var errors = totals[h];
                        var count = errors.Count;
                        if (count == 0 && Horizons[h] > ComparisonHorizon) continue; // the tuned plan is shorter than this
                        var line = string.Format(CultureInfo.InvariantCulture,
                            "[PlanTrace] faction={0} behavior={1} horizon_s={2:F1} samples={3} target_samples={4} " +
                            "own_pos={5:F3} own_heading_deg={6:F3} target_pos={7:F3} target_heading_deg={8:F3} " +
                            "own_baseline_pos={9:F3} target_baseline_pos={10:F3}",
                            faction.id, behavior, Horizons[h], count, errors.TargetCount, errors.OwnPosition / count,
                            errors.OwnHeading / count, errors.TargetPosition / errors.TargetCount,
                            errors.TargetHeading / errors.TargetCount, errors.OwnBaseline / count,
                            errors.TargetBaseline / errors.TargetCount);
                        Debug.Log(line);
                        rows.Add((faction.id, behavior, Horizons[h], errors));
                    }

                    ClearFight();
                }
            }

            Assert.That(rows, Is.Not.Empty, "the run has factions to trace");
            foreach (var row in rows)
                Assert.That(row.Errors.Count, Is.GreaterThanOrEqualTo(MinimumSamples),
                    $"{row.Faction} {row.Behavior} at {row.Horizon:F1} s has too few completed predictions");

            foreach (var faction in rows.Where(row => row.Horizon == ComparisonHorizon).GroupBy(row => row.Faction))
            {
                var count = faction.Sum(row => row.Errors.Count);
                var planMean = faction.Sum(row => row.Errors.OwnPosition) / count;
                var baselineMean = faction.Sum(row => row.Errors.OwnBaseline) / count;
                Assert.That(planMean, Is.LessThan(baselineMean),
                    $"{faction.Key} one-second mean position error across the three hero behaviors");
            }
        }

        private IEnumerator TraceFight(FactionRank rank, string behavior, ErrorTotals[] totals)
        {
            unitsHost = new GameObject("PlanTraceUnits");
            units = unitsHost.AddComponent<UnitService>();
            fightProjectiles = ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);

            var hero = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.PlanePose(GamePlane.Normal, GamePlane.Right), null);
            var position = new Vector2(0f, 28f);
            var enemy = units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(position),
                GamePlane.PlanePose(GamePlane.Normal, -GamePlane.Forward), null, rank.Loadout);
            hero.Damage.AlwaysInvulnerable = enemy.Damage.AlwaysInvulnerable = true;
            var mpc = ((AIFlight)enemy.Flight).Navigator.mpc;
            var pending = Horizons.Select(_ => new Queue<Prediction>()).ToArray();
            var tick = new WaitForFixedUpdate();

            yield return tick;
            hero.Body.linearVelocity = GamePlane.Right * HeroSpeed;
            var startedAt = Time.fixedTimeAsDouble;
            var previousTime = startedAt;
            var previousOwn = enemy.Kinematics;
            var previousTarget = hero.Kinematics;
            var seenSolve = mpc.SolveCount;
            var turnRate = behavior == "circle" ? CircleTurnRate : 0f;

            while (previousTime - startedAt < FightSeconds)
            {
                hero.Movement.Drive(behavior == "coast" ? default : Cruise(previousTarget, hero.Dynamics, turnRate));
                yield return tick;

                // KinematicsPoller snapshots the step start, the same instant the pilot plans from.
                var now = Time.fixedTimeAsDouble;
                var own = enemy.Kinematics;
                var target = hero.Kinematics;
                for (var h = 0; h < pending.Length; h++)
                {
                    while (pending[h].Count > 0 && pending[h].Peek().At <= now)
                    {
                        var prediction = pending[h].Dequeue();
                        var fraction = (float)((prediction.At - previousTime) / (now - previousTime));
                        Compare(ref totals[h], in prediction, previousOwn, own, previousTarget, target, fraction);
                    }
                }

                if (mpc.SolveCount != seenSolve && now - startedAt >= WarmupSeconds)
                {
                    for (var h = 0; h < Horizons.Length; h++)
                        if (CopyPrediction(mpc, now, Horizons[h], own, target) is { } prediction)
                            pending[h].Enqueue(prediction);
                }

                seenSolve = mpc.SolveCount;
                previousTime = now;
                previousOwn = own;
                previousTarget = target;
            }
        }

        private void ClearFight()
        {
            fightProjectiles?.ReturnAllToPool();
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            fightProjectiles = null;
        }

        private static Prediction? CopyPrediction(Mpc mpc, double now, float horizon, Kinematics own, Kinematics target)
        {
            var config = mpc.Config;
            var step = 0;
            var start = 0f;
            while (step < config.horizon - 1 && start + config.StepDt(step) < horizon) start += config.StepDt(step++);
            if (step == config.horizon - 1) return null;
            var fraction = (horizon - start) / config.StepDt(step);

            // PredictedStates holds step ends; EnemyStates holds step starts.
            var ownStart = step > 0 ? mpc.PredictedStates[step - 1] : mpc.LastInitialState;
            var predictedOwn = Between(ownStart, mpc.PredictedStates[step], fraction);
            State? predictedTarget = mpc.Solver.LastEnemyStateCount > 0
                ? Between(mpc.Solver.EnemyStates[step], mpc.Solver.EnemyStates[step + 1], fraction)
                : null;
            return new Prediction(now + horizon, predictedOwn, predictedTarget,
                own.pos + own.vel * horizon, target.pos + target.vel * horizon);
        }

        private static State Between(State from, State to, float fraction) => new()
        {
            pos = Vector2.Lerp(from.pos, to.pos, fraction),
            yaw = Mathf.LerpAngle(from.yaw * Mathf.Rad2Deg, to.yaw * Mathf.Rad2Deg, fraction) * Mathf.Deg2Rad,
        };

        private static void Compare(ref ErrorTotals errors, in Prediction prediction,
            Kinematics previousOwn, Kinematics own, Kinematics previousTarget, Kinematics target, float fraction)
        {
            var ownPosition = Vector2.Lerp(previousOwn.pos, own.pos, fraction);
            var ownHeading = Mathf.LerpAngle(previousOwn.yaw, own.yaw, fraction);
            errors.Count++;
            errors.OwnPosition += Vector2.Distance(ownPosition, prediction.Own.pos);
            errors.OwnHeading += Mathf.Abs(Mathf.DeltaAngle(ownHeading, prediction.Own.yaw * Mathf.Rad2Deg));
            errors.OwnBaseline += Vector2.Distance(ownPosition, prediction.OwnBaseline);

            if (prediction.Target is not { } predictedTarget) return;
            var targetPosition = Vector2.Lerp(previousTarget.pos, target.pos, fraction);
            var targetHeading = Mathf.LerpAngle(previousTarget.yaw, target.yaw, fraction);
            errors.TargetCount++;
            errors.TargetPosition += Vector2.Distance(targetPosition, predictedTarget.pos);
            errors.TargetHeading += Mathf.Abs(Mathf.DeltaAngle(targetHeading, predictedTarget.yaw * Mathf.Rad2Deg));
            errors.TargetBaseline += Vector2.Distance(targetPosition, prediction.TargetBaseline);
        }

        private static FlightInput Cruise(in Kinematics motion, in Dynamics dynamics, float turnRate)
        {
            const float responseSeconds = 0.25f;
            var forward = motion.Forward;
            var right = new Vector2(forward.y, -forward.x);
            var acceleration = (forward * HeroSpeed - motion.vel) / responseSeconds +
                motion.vel * dynamics.linearDrag - right * (HeroSpeed * turnRate);
            var forwardForce = Vector2.Dot(acceleration, forward) * dynamics.mass;
            var strafeCapacity = Mathf.Lerp(dynamics.maxStrafeAcc, dynamics.minStrafeAcc, motion.Speed / dynamics.maxSpeed);
            var yawAcceleration = (turnRate - motion.yawRate * Mathf.Deg2Rad) / responseSeconds + turnRate * dynamics.angularDrag;
            return new FlightInput
            {
                thrust = Mathf.Clamp(forwardForce / (forwardForce >= 0f ? dynamics.forwardAcc : dynamics.reverseAcc), -1f, 1f),
                strafe = Mathf.Clamp(Vector2.Dot(acceleration, right) * dynamics.mass / strafeCapacity, -1f, 1f),
                yawTorque = Mathf.Clamp(yawAcceleration * dynamics.yawInertia / dynamics.yawTorque, -1f, 1f),
            };
        }
    }
}
#endif
