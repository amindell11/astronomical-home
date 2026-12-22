#if UNITY_EDITOR
using AI.Navigation.MPC;
using Movement;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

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
            squadPlans = new NativeArray<float4>(0, Allocator.Persistent),
        };

        [OneTimeTearDown]
        public void DisposeQuietCost()
        {
            QuietCost.obstacles.Dispose();
            QuietCost.coverAsteroids.Dispose();
            QuietCost.enemyStates.Dispose();
            QuietCost.squadPlans.Dispose();
        }

        private static int LongestSameSignRun(NativeArray<Control> candidates, int candidate)
        {
            var longest = 0;
            var run = 0;
            var prevSign = 0;
            for (var j = 0; j < Horizon; j++)
            {
                var v = candidates[candidate * Horizon + j].strafe;
                var sign = v > 0f ? 1 : (v < 0f ? -1 : 0);
                run = (sign != 0 && sign == prevSign) ? run + 1 : 1;
                if (run > longest) longest = run;
                prevSign = sign;
            }
            return longest;
        }

        [Test]
        public void KnotNoise_HoldsStrafeSignForFivePlusSteps_AtMeaningfulProbability()
        {
            WithCandidates(candidates =>
            {
                // Candidate 0 is the pure warm start — skip it.
                var held = 0;
                for (var i = 1; i < Samples; i++)
                    if (LongestSameSignRun(candidates, i) >= 5) held++;

                var fraction = held / (float)(Samples - 1);
                // With 5 knots over 17 steps (segment length 4), a >=5-step hold needs two
                // adjacent knots of equal sign: P >= 1 - 0.5^4 ~= 0.94 per candidate.
                // Assert well below that to stay robust to seed choice.
                Assert.That(fraction, Is.GreaterThan(0.5f),
                    $"Only {fraction:P0} of candidates held strafe sign for >=5 consecutive steps; " +
                    "correlated noise should make sustained maneuvers common, not rare.");
            });
        }
    }
}
#endif
