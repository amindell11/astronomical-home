#if UNITY_EDITOR
using System;
using AI.Scanning;
using Movement;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Solver-level tests for the extracted <see cref="Mpc"/> planner. These drive
    /// <c>Mpc.Plan(in MpcInputs)</c> directly — no ship, physics, or decision seam.
    /// Assertions are differential (compare two configurations) or invariants held across a
    /// seed sweep, so they're robust to the sampler's stochasticity.
    /// </summary>
    [Category("MPC")]
    public class MpcSolverTests
    {
        private const string MpcSettingsPath = "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset";
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";

        private MpcSettings settings;
        private Dynamics dynamics;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(MpcSettingsPath);
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(settings, Is.Not.Null, $"Missing MPC settings at {MpcSettingsPath}");
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");
            dynamics = ship.ResolveStats().Dynamics;
        }

        private static MpcInputs VelocityInputs(float2 velocityReference) => new()
        {
            kinematics = default,                 // ship at rest at origin, yaw 0 (nose +Y)
            velocityReference = velocityReference,
            enemyYaw = float.NaN,                 // no enemy
            obstacleScan = default,
            enableObstacleAvoidance = false,
        };

        // Averaged over several warm-started solves so per-solve sampling noise cancels out.
        private float SolveTerminalYaw(MpcInputs inputs, int warmup = 8, int average = 6)
        {
            using var mpc = new Mpc(settings, dynamics, 0u);
            for (var i = 0; i < warmup; i++) mpc.Plan(in inputs);

            var yawSum = 0f;
            for (var i = 0; i < average; i++)
            {
                mpc.Plan(in inputs);
                yawSum += mpc.PredictedStates[^1].yaw;
            }
            return yawSum / average;
        }

        private Control[] SolveSequence(int seed, MpcInputs inputs, int solves = 6)
        {
            using var mpc = new Mpc(settings, dynamics, (uint)seed);
            for (var i = 0; i < solves; i++) mpc.Plan(in inputs);
            return (Control[])mpc.BestSequence.Clone();
        }

        // Candidate noise is where the injected seed acts. The elite-averaged control converges
        // toward the same near-optimum regardless of seed (good MPC behavior), so divergence is
        // asserted here, at the raw candidate buffer, not on the planned output.
        private Control[] SolveCandidates(int seed, MpcInputs inputs)
        {
            using var mpc = new Mpc(settings, dynamics, (uint)seed);
            mpc.Plan(in inputs);
            var solver = mpc.Solver;
            var count = solver.LastSampleCount * solver.LastHorizon;
            var snapshot = new Control[count];
            for (var i = 0; i < count; i++) snapshot[i] = solver.Candidates[i];
            return snapshot;
        }

        private static bool SequencesEqual(Control[] a, Control[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
                if (a[i].thrust != b[i].thrust || a[i].strafe != b[i].strafe ||
                    a[i].yawTorque != b[i].yawTorque)
                    return false;
            return true;
        }

        [Test]
        public void Plan_SameSeedAndInputs_ReplaysIdenticalControls()
        {
            var inputs = VelocityInputs(new float2(6f, 3f));
            var first = SolveSequence(1234, inputs);
            var second = SolveSequence(1234, inputs);

            Assert.That(SequencesEqual(first, second), Is.True,
                "A fixed seed with identical inputs must reproduce the same planned controls bit-for-bit.");
        }

        [Test]
        public void Plan_DifferentSeeds_SampleDifferentCandidateNoise()
        {
            var inputs = VelocityInputs(new float2(6f, 3f));
            Assert.That(SequencesEqual(SolveCandidates(1, inputs), SolveCandidates(2, inputs)), Is.False,
                "Two ships with different seeds must sample different candidate noise.");
        }

        [Test]
        public void Plan_AimSlot_SteersYawTowardTheAnchor()
        {
            var aim = new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } };
            var left = VelocityInputs(float2.zero);
            left.sentence = aim;
            left.enemyPos = new float2(-20f, 0f);    // bearing +90°
            left.enemyYaw = 0f;
            var right = left;
            right.enemyPos = new float2(20f, 0f);    // bearing -90°

            var yawLeft = SolveTerminalYaw(left);
            var yawRight = SolveTerminalYaw(right);

            Assert.That(yawLeft, Is.GreaterThan(yawRight),
                "Anchors on opposite sides should drive planned yaw in opposite directions");
        }

        private static readonly uint[] SelectionSeeds = { 1u, 2u, 3u, 4u, 5u, 6u, 7u, 8u };

        // Full-speed run at a rock the coasting incumbent hits: swerves clear it on either side, and their average can steer back in.
        private static MpcInputs RockAheadInputs() => new()
        {
            kinematics = new Kinematics(Vector2.zero, new Vector2(0f, 25f), 0f, 0f, 0f),
            dt = 0.02f,
            velocityReference = new float2(0f, 25f),
            enemyYaw = float.NaN,
            obstacleScan = new ObstacleScan(new[] { new DetectedObstacle(new Vector3(0f, 30f, 0f), 4f, null) }, 1),
            enableObstacleAvoidance = true,
        };

        [Test]
        public void Plan_ReportedCost_IsTheEmittedSequencesScore_AndNothingItSampledBeatsIt()
        {
            foreach (var seed in SelectionSeeds)
            {
                using var mpc = new Mpc(settings, dynamics, seed);
                var inputs = RockAheadInputs();
                for (var solve = 0; solve < 6; solve++)
                {
                    var cost = mpc.Plan(in inputs).cost;
                    var emitted = mpc.Solver.Breakdown(mpc.BestSequence, mpc.Solver.LastWinningAction, mpc.Solver.LastHorizon);

                    Assert.That(emitted.total, Is.EqualTo(cost).Within(1e-3f * math.max(1f, math.abs(cost))),
                        $"Seed {seed}, solve {solve}: the reported cost must be the emitted plan's own score.");
                    var bestSampled = float.PositiveInfinity;
                    for (var i = 0; i < mpc.Solver.LastSampleCount; i++)
                        bestSampled = math.min(bestSampled, mpc.Solver.Costs[i]);
                    Assert.That(cost, Is.LessThanOrEqualTo(bestSampled),
                        $"Seed {seed}, solve {solve}: the ship flew a worse plan than one it had in hand.");
                }
            }
        }

        [Test]
        public void StretchedHorizon_TimeResampleWarmStart_PreservesFeatureTime()
        {
            var stretched = ScriptableObject.CreateInstance<MpcSettings>();
            try
            {
                stretched.horizonSeconds = 1.7f;
                stretched.rolloutDt = 0.1f;
                stretched.horizonStretch = 2f;

                using var mpc = new Mpc(stretched, Dynamics.Default, 1u);
                var cfg = mpc.Config;
                // Place an interior pulse at slot N-2 (leaving tail slot N-1 at 0 so ZOH tail-hold does not fill behind it).
                var pulseSlot = cfg.horizon - 2;
                var pulseStart = 0f;
                for (var i = 0; i < pulseSlot; i++) pulseStart += cfg.StepDt(i);

                // Exact single-shot shift by 1.4s leaves slot 0 untouched (old index shift would have landed slot 15 near slot 1).
                mpc.BestSequence[pulseSlot] = new Control { thrust = 1f };
                mpc.ShiftWarmStartByTime(1.4f);
                Assert.AreEqual(0f, mpc.BestSequence[0].thrust, 1e-5f,
                    $"Single 1.4s shift of pulse at {pulseStart:F2}s must not reach slot 0");

                // Repeated 50 Hz ticks over 1.4s keep slot 0 low and peak near pulseStart - 1.4s (~0.75s).
                Array.Clear(mpc.BestSequence, 0, cfg.horizon);
                mpc.BestSequence[pulseSlot] = new Control { thrust = 1f };
                for (var tick = 0; tick < 70; tick++)
                    mpc.ShiftWarmStartByTime(0.02f);

                Assert.Less(mpc.BestSequence[0].thrust, 0.15f,
                    $"Stretched warm-start pulse at {pulseStart:F2}s must not reach slot 0 after only 1.4s");

                var peakIdx = 0;
                for (var i = 1; i < cfg.horizon; i++)
                    if (mpc.BestSequence[i].thrust > mpc.BestSequence[peakIdx].thrust) peakIdx = i;
                var peakTime = 0f;
                for (var i = 0; i < peakIdx; i++) peakTime += cfg.StepDt(i);
                Assert.That(peakTime, Is.InRange(0.45f, 1.05f),
                    $"Shifted pulse peak should sit near {pulseStart - 1.4f:F2}s, got {peakTime:F2}s (slot {peakIdx})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stretched);
            }
        }

        // NOTE: A projectile-lead facing test (enemy moving, projectileSpeed > 0 shifts the
        // planned facing toward the intercept) belongs here, but at base facing weights the
        // shift is sub-degree, so it isn't meaningfully assertable. Revive with an
        // amplified-wFacing settings asset.
    }
}
#endif
