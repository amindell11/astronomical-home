#if UNITY_EDITOR
using AI.Navigation;
using AI.Navigation.MPC;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Unity.Mathematics;
using UnityEngine;

namespace Tests.EditMode.Navigation
{
    [Category("MPC")]
    public class TargetControlsTests
    {
        private const float FixedDt = 0.02f;
        private const int ObservationTicks = 60;
        private static readonly ShipId Anchor = new(1);
        private static readonly Dynamics Hull = new(mass: 100f, forwardAcc: 900f, reverseAcc: 450f,
            maxStrafeAcc: 750f, minStrafeAcc: 300f, maxSpeed: 45f, maxYawRate: 4f,
            yawTorque: 240f, angularDrag: 2f, linearDrag: 0.35f, yawInertia: 100f,
            bankDamping: 220f, maxBankAngleRad: 0.7f);

        private MpcSettings settings;
        private Config config;
        private SolverBuffers solver;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<MpcSettings>();
            settings.horizonSeconds = 2f;
            settings.rolloutDt = 0.1f;
            settings.horizonStretch = 1.5f;
            settings.samples = 1;
            config = settings.ToConfig();
            solver = new SolverBuffers(1);
        }

        [TearDown]
        public void TearDown()
        {
            solver.Dispose();
            Object.DestroyImmediate(settings);
        }

        [TestCase(0.5f, 0f, 1f, TestName = "TargetTrack_FollowsAFullTurn")]
        [TestCase(0f, 0f, 0f, TestName = "TargetTrack_LetsACoastingShipSlowDown")]
        [TestCase(1f, 0f, 0f, TestName = "TargetTrack_FollowsAHardBurn")]
        [TestCase(-0.6f, -0.55f, -0.35f, TestName = "TargetTrack_FollowsReverseThrustWhileBanking")]
        public void TargetTrack_RollsOutTheObservedControls(float thrust, float strafe, float yawTorque)
        {
            var held = new Control { thrust = thrust, strafe = strafe, yawTorque = yawTorque };
            var estimator = new TargetControls();
            var expected = new State { vel = new float2(1f, 6f), yaw = 0.15f, yawRate = 0.6f };
            var inferred = ObserveControls(ref estimator, ref expected, held);
            LoadTrack(expected, inferred);

            var travelled = 0f;
            var turned = 0f;
            var maxPositionError = 0f;
            var maxHeadingError = 0f;
            for (var i = 1; i < config.horizon; i++)
            {
                var next = Model.Step(expected, held, Hull, config.StepDt(i - 1));
                travelled += math.distance(next.pos, expected.pos);
                turned += math.abs(Cost.WrapRadians(next.yaw - expected.yaw));
                var predicted = solver.EnemyStates[i];
                maxPositionError = math.max(maxPositionError, math.distance(predicted.pos, next.pos));
                maxHeadingError = math.max(maxHeadingError, math.abs(Cost.WrapRadians(predicted.yaw - next.yaw)));
                expected = next;
            }

            Assert.That(maxPositionError, Is.LessThan(travelled * 0.01f));
            Assert.That(maxHeadingError, Is.LessThan(turned * 0.03f));
        }

        [TestCase(false, TestName = "TargetTrack_NewAnchorStartsWithSteadyMotion")]
        [TestCase(true, TestName = "TargetTrack_TickGapRestartsWithSteadyMotion")]
        public void TargetTrack_RestartsWithSteadyMotion(bool skipTick)
        {
            var estimator = new TargetControls();
            var previous = new State();
            ObserveControls(ref estimator, ref previous, new Control { thrust = 1f, yawTorque = -1f });

            var observed = new State { pos = new float2(6f, -4f), vel = new float2(1f, 4f), yaw = 0.2f, yawRate = 0.65f };
            var anchor = skipTick ? Anchor : new ShipId(2);
            var fixedTime = (ObservationTicks + (skipTick ? 2 : 1)) * (double)FixedDt;
            LoadTrack(observed, estimator.Observe(anchor, observed, Hull, fixedTime, FixedDt));

            var elapsed = 0f;
            for (var i = 0; i < config.horizon - 1; i++) elapsed += config.StepDt(i);
            var predicted = solver.EnemyStates[config.horizon - 1];
            var travel = observed.vel * elapsed;
            var turn = observed.yawRate * elapsed;
            Assert.That(math.distance(predicted.pos, observed.pos + travel), Is.LessThan(math.length(travel) * 0.001f));
            Assert.That(math.abs(Cost.WrapRadians(predicted.yaw - observed.yaw - turn)), Is.LessThan(turn * 0.001f));
        }

        private static Control? ObserveControls(ref TargetControls estimator, ref State state, Control held)
        {
            var inferred = estimator.Observe(Anchor, state, Hull, 0d, FixedDt);
            for (var tick = 1; tick <= ObservationTicks; tick++)
            {
                state = Model.Step(state, held, Hull, FixedDt);
                inferred = estimator.Observe(Anchor, state, Hull, tick * (double)FixedDt, FixedDt);
            }
            return inferred;
        }

        private void LoadTrack(State state, Control? control)
        {
            var inputs = new MpcInputs
            {
                enemyPos = state.pos,
                enemyVel = state.vel,
                enemyYaw = state.yaw,
                enemyYawRate = state.yawRate,
                enemyDynamics = Hull,
                enemyControl = control,
            };
            solver.Load(default, in inputs, in config, settings);
        }
    }
}
#endif
