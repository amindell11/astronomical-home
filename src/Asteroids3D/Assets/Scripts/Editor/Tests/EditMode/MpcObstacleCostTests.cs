#if UNITY_EDITOR
using AI.Navigation.MPC;
using AI.Scanning;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Unit tests for the obstacle costs: the hard hull-overlap collision term (bank narrowing
    /// applied to the hull radius, not padding) and the collision-course-gated turn-away term.
    /// </summary>
    [Category("MPC")]
    public class MpcObstacleCostTests
    {
        // Mirrors the live DefaultSettings.asset dynamics the solver runs with.
        private const float ShipRadius = 1.4f;
        private const float SafetyMargin = 0.1f;
        private const float MaxBankRad = 35f * Mathf.Deg2Rad;
        private const float MaxLatAccel = 6f;   // best-case strafe accel (maxStrafeAcc / mass)
        private const float CollisionPenalty = 1000f;

        private static Config CollisionOnlyConfig() => new()
        {
            dt = 0.1f,
            horizon = 17,
            shipRadius = ShipRadius,
            collisionSafetyMargin = SafetyMargin,
            collisionPenalty = CollisionPenalty,
            maxBankAngleRad = MaxBankRad,
            maxLatAccel = MaxLatAccel,
            // Every weight left at 0 so Evaluate's total isolates the collision term.
        };

        private static void WithObstacles(float2[] positions, float radius,
            System.Action<NativeArray<ObstacleData>> assert)
        {
            var obstacles = new NativeArray<ObstacleData>(positions.Length, Allocator.Temp);
            try
            {
                for (var i = 0; i < positions.Length; i++)
                    obstacles[i] = new ObstacleData { position = positions[i], radius = radius };
                assert(obstacles);
            }
            finally
            {
                obstacles.Dispose();
            }
        }

        [Test]
        public void MovingObstacle_CollisionUsesRolloutTime()
        {
            var cfg = CollisionOnlyConfig();
            WithObstacles(new[] { new float2(10f, 0f) }, 2f, obstacles =>
            {
                var obstacle = obstacles[0];
                obstacle.velocity = new float2(-10f, 0f);
                obstacles[0] = obstacle;
                var input = new CostInput { obstacles = obstacles, obstacleCount = 1, enemyYaw = float.NaN };
                Assert.That(Cost.Evaluate(default, default, default, input, cfg, stepTime: 0f), Is.Zero);
                Assert.That(Cost.Evaluate(default, default, default, input, cfg, stepTime: 1f), Is.GreaterThanOrEqualTo(CollisionPenalty));
            });
        }

        [TestCase(0f, 8f, true, false, TestName = "WingmanPlan_CurvesAwayFromLinearCollision")]
        [TestCase(8f, 0f, true, true, TestName = "WingmanPlan_CurvesIntoPath")]
        [TestCase(0f, 8f, false, true, TestName = "WingmanWithoutPlan_StaysLinear")]
        public void FriendlyObstacle_UsesMatchingPlan(float liveY, float plannedY, bool hasPlan, bool collides)
        {
            var cfg = CollisionOnlyConfig();
            cfg.dt = 0.5f;
            cfg.horizon = 2;
            cfg.wObstacle = 1f;
            cfg.wingmanSeparationRadius = 1f;
            cfg.wWingmanSeparation = 1f;

            var id = new ShipId(1);
            var pos = new float2(5f, liveY);
            var vel = new float2(-10f, 0f);
            var obstacle = new DetectedObstacle(GamePlane.PlanePointToWorld(new Vector2(pos.x, pos.y)),
                1f, null, new Vector2(vel.x, vel.y), isFriendly: true, shipId: id);
            var plan = new[]
            {
                new State { pos = new float2(0f, plannedY), vel = new float2(0f, plannedY > 0f ? 10f : -10f) },
                new State { pos = new float2(0f, 8f - plannedY) },
            };
            var otherPlan = new[] { new State { pos = new float2(0f, collides ? 8f : 0f) } };
            var mates = new[]
            {
                new SquadMatePlan(otherPlan, default, default, new ShipId(2)),
                new SquadMatePlan(hasPlan ? plan : null, pos, vel, id),
            };
            var inputs = new MpcInputs
            {
                enemyYaw = float.NaN,
                obstacleScan = new ObstacleScan(new[] { obstacle }, 1),
                squadPlans = new SquadPlanScan(mates, mates.Length),
                enableObstacleAvoidance = true,
            };

            using var solver = new SolverBuffers(0u);
            var settings = ScriptableObject.CreateInstance<MpcSettings>();
            try
            {
                settings.samples = 1;
                var input = solver.Load(default, in inputs, in cfg, settings);
                var live = Cost.EvaluateBreakdown(new State { pos = pos }, default, default, input, cfg, step: 0, stepTime: 0f);
                Assert.That(live.collision, Is.EqualTo(cfg.collisionPenalty), "step 0 uses the live position");

                CostBreakdown AtSecondStep(float2 ship) => Cost.EvaluateBreakdown(new State { pos = ship },
                    default, default, input, cfg, step: 1, stepTime: cfg.StepDt(0));

                var onPath = AtSecondStep(float2.zero);
                Assert.That(onPath.collision, Is.EqualTo(collides ? cfg.collisionPenalty : 0f));
                Assert.That(onPath.wingman > 0f, Is.EqualTo(collides), "separation uses the predicted position");
                Assert.That(AtSecondStep(new float2(0f, -5f)).obstacle > 0f, Is.EqualTo(hasPlan && collides),
                    "turn-away uses the predicted velocity");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Collision_JustTooNarrowGap_UnbankedHits_MaxBankClears()
        {
            // Gap between two discs of radius 2 centered at x = ±3.4:
            //   unbanked hull 1.4 + 0.1 = 1.5  → collision range 3.5  > 3.4 → hit
            //   max-bank hull 1.4·cos35° + 0.1 ≈ 1.247 → range ≈ 3.247 < 3.4 → clear
            var cfg = CollisionOnlyConfig();
            WithObstacles(new[] { new float2(-3.4f, 0f), new float2(3.4f, 0f) }, 2f, obstacles =>
            {
                var input = new CostInput { obstacles = obstacles, obstacleCount = obstacles.Length, enemyYaw = float.NaN };
                var state = new State(); // ship at the gap center, at rest

                var unbanked = Cost.Evaluate(state, new Control(), new Control(), input, cfg);
                var banked = Cost.Evaluate(state, new Control { strafe = 1f }, new Control(), input, cfg);

                Assert.That(unbanked, Is.GreaterThanOrEqualTo(CollisionPenalty),
                    "Unbanked hull overlaps the gap walls — the collision penalty must fire");
                Assert.That(banked, Is.LessThan(1f),
                    "At max strafe the bank-narrowed hull fits the gap — no collision, and the " +
                    "admissibility term is zero at rest");

                var fast = new State { vel = new float2(0f, 25f) }; // flying along the gap axis
                Assert.That(Cost.Evaluate(fast, new Control { strafe = 1f }, new Control(), input, cfg),
                    Is.LessThan(CollisionPenalty), "Speed must not widen the hull: a gap that fits, fits at any pace");
            });
        }

        [Test]
        public void TurnAway_MonotonicInClosingSpeed_AndZeroWhenAvoidable()
        {
            // One obstacle dead ahead at 20 u: corridor = 2 + 1.5 = 3.5.
            // Sidestep boundary: ½·a·(d/v)² == corridor → v = d·sqrt(a / (2·corridor)) ≈ 18.5.
            var hull = ShipRadius + SafetyMargin;
            const float corridor = 2f + ShipRadius + SafetyMargin;
            WithObstacles(new[] { new float2(0f, 20f) }, 2f, obstacles =>
            {
                var prev = 0f;
                for (var v = 1f; v <= 30f; v += 1f)
                {
                    var cost = Cost.TurnAwayCost(float2.zero, new float2(0f, v),
                        obstacles, obstacles.Length, hull, MaxLatAccel);

                    Assert.That(cost, Is.GreaterThanOrEqualTo(prev - 1e-5f),
                        $"Turn-away cost decreased between v={v - 1} and v={v}");
                    Assert.That(cost, Is.InRange(0f, 1f));

                    // Below the sidestep boundary the state must be completely free.
                    var dTurn = 0.5f * MaxLatAccel * (20f / v) * (20f / v);
                    if (dTurn > corridor)
                        Assert.That(cost, Is.Zero, $"Avoidable state at v={v} must cost nothing");
                    prev = cost;
                }

                Assert.That(prev, Is.GreaterThan(0f),
                    "At max speed the sidestep no longer covers the corridor — cost must be positive");
            });
        }

        [Test]
        public void TurnAway_CollisionCourseGate_OffPathObstacleIsFree()
        {
            // Obstacle 5 u off the velocity axis, corridor 3.5: the ship already passes clear,
            // so even a fast dead-straight rollout pays nothing — a weaving pursuer steers
            // around off-course rocks for free.
            var hull = ShipRadius + SafetyMargin;
            WithObstacles(new[] { new float2(5f, 10f) }, 2f, obstacles =>
            {
                var cost = Cost.TurnAwayCost(float2.zero, new float2(0f, 25f),
                    obstacles, obstacles.Length, hull, MaxLatAccel);
                Assert.That(cost, Is.Zero);
            });
            WithObstacles(new[] { new float2(0f, 4f) }, 2f, obstacles =>
            {
                var cost = Cost.TurnAwayCost(float2.zero, new float2(0f, -25f),
                    obstacles, obstacles.Length, hull, MaxLatAccel);
                Assert.That(cost, Is.Zero, "a rock close behind a ship flying away is free too");
            });
        }

        [Test]
        public void CollidingRollout_OutCosts_EveryNonCollidingState()
        {
            var dynamics = Dynamics.Default;
            var guids = AssetDatabase.FindAssets($"t:{nameof(MpcSettings)}", new[] { "Assets/Settings/AI/MPC" });
            Assert.IsNotEmpty(guids, "no MPC settings found");
            WithObstacles(new[] { new float2(0f, 2f) }, 2f, obstacles =>
            {
                var input = new CostInput { obstacles = obstacles, obstacleCount = obstacles.Length, enemyYaw = float.NaN };
                var headlong = new State { pos = new float2(0f, -8f), vel = new float2(0f, dynamics.maxSpeed) };
                foreach (var guid in guids)
                {
                    var settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(AssetDatabase.GUIDToAssetPath(guid));
                    var cfg = settings.ToConfig();
                    cfg.ApplyDynamics(in dynamics);

                    var overlapping = Cost.Evaluate(new State(), new Control(), new Control(), input, cfg);
                    var closingFast = Cost.Evaluate(headlong, new Control(), new Control(), input, cfg);
                    Assert.That(overlapping, Is.GreaterThan(closingFast * 10f),
                        $"{settings.name}: no shot or speed may be worth flying into a rock");
                }
            });
        }
    }
}
#endif
