#if UNITY_EDITOR
using AI.Navigation.MPC;
using Movement;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Sampler-level tests for the knot-interpolated (time-correlated) exploration noise
    /// in <see cref="SolveCandidatesJob"/>. i.i.d. per-step Gaussian noise almost never
    /// holds one control sign long enough to express a sustained maneuver; knot-based noise
    /// must, by construction. These drive the job directly with a fixed seed — no ship,
    /// solver, or assets.
    /// </summary>
    [Category("MPC")]
    public class MpcCorrelatedNoiseTests
    {
        private const int Horizon = 17;    // matches live horizonSeconds 1.7 / rolloutDt 0.1
        private const int Samples = 256;
        private const int NoiseKnots = 5;
        private const float NoiseStd = 0.75f;
        private const uint Seed = 12345;

        /// <summary>Runs the candidate-generation job over a zero warm start and hands the
        /// candidate buffer to the assertion. Zero warm start means candidate values ARE the
        /// (clamped) noise, so sign structure is directly observable.</summary>
        private static void WithCandidates(System.Action<NativeArray<Control>> assert)
        {
            var warmStart = new NativeArray<Control>(Horizon, Allocator.TempJob);
            var candidates = new NativeArray<Control>(Samples * Horizon, Allocator.TempJob);
            var costs = new NativeArray<float>(Samples, Allocator.TempJob);
            var actions = new NativeArray<CandidateAction>(Samples, Allocator.TempJob);
            try
            {
                new SolveCandidatesJob
                {
                    warmStart = warmStart,
                    candidates = candidates,
                    costs = costs,
                    candidateActions = actions,
                    costInput = QuietCost,
                    cfg = new Config { horizon = Horizon, dt = 0.1f },
                    dynamics = Dynamics.Default,
                    noiseStd = NoiseStd,
                    noiseKnots = NoiseKnots,
                    rngSeed = Seed,
                    sampleCount = Samples,
                }.Schedule(Samples, 1).Complete();

                assert(candidates);
            }
            finally
            {
                warmStart.Dispose();
                candidates.Dispose();
                costs.Dispose();
                actions.Dispose();
            }
        }

        private static CostInput QuietCost;

        [OneTimeSetUp]
        public void AllocateQuietCost() => QuietCost = new CostInput
        {
            enemyYaw = float.NaN,
            velocityReference = new float2(float.NaN, float.NaN),
            obstacles = new NativeArray<ObstacleData>(0, Allocator.Persistent),
            coverAsteroids = new NativeArray<ObstacleData>(0, Allocator.Persistent),
            enemyStates = new NativeArray<State>(0, Allocator.Persistent),
            squadPlans = new NativeArray<float2>(0, Allocator.Persistent),
        };

        [OneTimeTearDown]
        public void DisposeQuietCost()
        {
            QuietCost.obstacles.Dispose();
            QuietCost.coverAsteroids.Dispose();
            QuietCost.enemyStates.Dispose();
            QuietCost.squadPlans.Dispose();
        }

        private static int LongestSameSignRun(NativeArray<Control> candidates, int candidate, int channel)
        {
            var longest = 0;
            var run = 0;
            var prevSign = 0;
            for (var j = 0; j < Horizon; j++)
            {
                var v = Channel(candidates[candidate * Horizon + j], channel);
                var sign = v > 0f ? 1 : (v < 0f ? -1 : 0);
                run = (sign != 0 && sign == prevSign) ? run + 1 : 1;
                if (run > longest) longest = run;
                prevSign = sign;
            }
            return longest;
        }

        private static float Channel(Control u, int channel) =>
            channel == 0 ? u.thrust : channel == 1 ? u.strafe : u.yawTorque;

        [Test]
        public void KnotNoise_HoldsStrafeSignForFivePlusSteps_AtMeaningfulProbability()
        {
            WithCandidates(candidates =>
            {
                // Candidate 0 is the pure warm start — skip it.
                var held = 0;
                for (var i = 1; i < Samples; i++)
                    if (LongestSameSignRun(candidates, i, 1) >= 5) held++;

                var fraction = held / (float)(Samples - 1);
                // With 5 knots over 17 steps (segment length 4), a >=5-step hold needs two
                // adjacent knots of equal sign: P >= 1 - 0.5^4 ~= 0.94 per candidate.
                // Assert well below that to stay robust to seed choice.
                Assert.That(fraction, Is.GreaterThan(0.5f),
                    $"Only {fraction:P0} of candidates held strafe sign for >=5 consecutive steps; " +
                    "correlated noise should make sustained maneuvers common, not rare.");
            });
        }

        [Test]
        public void KnotNoise_SignFlipsBoundedByKnotCount()
        {
            WithCandidates(candidates =>
            {
                // Linear interpolation between knots is monotonic per segment, so each of the
                // (knots - 1) segments can flip a channel's sign at most once.
                const int maxFlips = NoiseKnots - 1;
                for (var i = 1; i < Samples; i++)
                for (var ch = 0; ch < 3; ch++)
                {
                    var flips = 0;
                    var prevSign = 0;
                    for (var j = 0; j < Horizon; j++)
                    {
                        var v = Channel(candidates[i * Horizon + j], ch);
                        var sign = v > 0f ? 1 : (v < 0f ? -1 : 0);
                        if (sign != 0 && prevSign != 0 && sign != prevSign) flips++;
                        if (sign != 0) prevSign = sign;
                    }
                    Assert.That(flips, Is.LessThanOrEqualTo(maxFlips),
                        $"Candidate {i} channel {ch} flipped sign {flips} times — noise is not knot-correlated.");
                }
            });
        }

        [Test]
        public void Candidate0_IsPureWarmStart()
        {
            WithCandidates(candidates =>
            {
                for (var j = 0; j < Horizon; j++)
                {
                    Assert.That(candidates[j].thrust, Is.Zero);
                    Assert.That(candidates[j].strafe, Is.Zero);
                    Assert.That(candidates[j].yawTorque, Is.Zero);
                }
            });
        }

        [Test]
        public void StretchedHorizon_AndTurnAndBurnProposal_WorkAsDesigned()
        {
            var settings = ScriptableObject.CreateInstance<MpcSettings>();
            settings.horizonSeconds = 1.7f;
            settings.rolloutDt = 0.1f;
            settings.horizonStretch = 2f;
            var cfg = settings.ToConfig();
            var dynamics = new Dynamics(
                mass: 215f, forwardAcc: 8100f, reverseAcc: 1800f, maxStrafeAcc: 4800f, minStrafeAcc: 3900f,
                maxSpeed: 21f, maxYawRate: 140f * Mathf.Deg2Rad, yawTorque: 18000f, angularDrag: 3f, linearDrag: 0.3f,
                yawInertia: 215f, shipRadius: 1.5f);

            var totalTime = 0f;
            for (var i = 0; i < cfg.horizon; i++)
                totalTime += cfg.StepDt(i);
            Assert.Greater(totalTime, 2.5f, "Stretched 17-step horizon must exceed 2.5 s lookahead");
            Assert.AreEqual(0.1f, cfg.StepDt(0), 1e-4f);
            Assert.AreEqual(0.2f, cfg.StepDt(cfg.horizon - 1), 1e-4f);

            var warmStart = new NativeArray<Control>(cfg.horizon, Allocator.TempJob);
            var candidates = new NativeArray<Control>(12 * cfg.horizon, Allocator.TempJob);
            var costs = new NativeArray<float>(12, Allocator.TempJob);
            var actions = new NativeArray<CandidateAction>(12, Allocator.TempJob);
            try
            {
                new SolveCandidatesJob
                {
                    warmStart = warmStart,
                    candidates = candidates,
                    costs = costs,
                    candidateActions = actions,
                    costInput = QuietCost,
                    initialState = new State { yaw = 0f },
                    cfg = cfg,
                    dynamics = dynamics,
                    noiseStd = 0.75f,
                    noiseKnots = 5,
                    rngSeed = 1u,
                    sampleCount = 12,
                    useProposals = true,
                    proposalYaw = math.PI,
                }.Schedule(12, 1).Complete();

                // Candidate 1 starts turning immediately (torque sized for inertia + dt) and burns forward once aligned.
                var firstStep = candidates[1 * cfg.horizon];
                var lateStep = candidates[1 * cfg.horizon + cfg.horizon - 1];
                Assert.Greater(math.abs(firstStep.yawTorque), 0.3f, "Turn-and-burn proposal must apply strong initial yaw");
                Assert.Greater(lateStep.thrust, 0.9f, "Turn-and-burn proposal must burn main thrust once turned");

                // With NaN proposalYaw, candidate 1 must NOT duplicate candidate 4 (right dodge).
                new SolveCandidatesJob
                {
                    warmStart = warmStart,
                    candidates = candidates,
                    costs = costs,
                    candidateActions = actions,
                    costInput = QuietCost,
                    initialState = new State { yaw = 0f },
                    cfg = cfg,
                    dynamics = dynamics,
                    noiseStd = 0.75f,
                    noiseKnots = 5,
                    rngSeed = 1u,
                    sampleCount = 12,
                    useProposals = true,
                    proposalYaw = float.NaN,
                }.Schedule(12, 1).Complete();
                Assert.AreNotEqual(candidates[4 * cfg.horizon].strafe, candidates[1 * cfg.horizon].strafe,
                    "NaN proposalYaw must not duplicate candidate 4");
            }
            finally
            {
                warmStart.Dispose();
                candidates.Dispose();
                costs.Dispose();
                actions.Dispose();
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }
    }
}
#endif
