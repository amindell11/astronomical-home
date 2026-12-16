#if UNITY_EDITOR
using Capture.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Harness.Episodes;
using Harness.Hosts;
using Harness.Hosts.Lanes;
using Harness.Probes;
using UnityEngine;

namespace Tests.EditMode.Harness
{
    /// <summary>Pins the harness parse boundary: the environment parses ONCE, before play mode, so every illegal value fails there instead of silently reshaping a running matrix.</summary>
    [Category("AI")]
    public class HarnessSpecEditModeTests
    {
        private static readonly string[] MatrixSelectors =
        {
            "RL_HARNESS_MATRIX", "RL_HARNESS_MATRIX_REFERENCE", "RL_HARNESS_MATRIX_ROSTER", "RL_HARNESS_MATRIX_KITS",
            "RL_HARNESS_MATRIX_ENEMIES", "RL_HARNESS_MATRIX_REFERENCE_BREAKOFF",
        };

        private HarnessSpec Parse(params string[] keyValuePairs) => Parse(true, keyValuePairs);

        // A null value leaves the variable unset; with no matrix selector given, a Lasers weapon pair is selected.
        private HarnessSpec Parse(bool hasGraphics, params string[] keyValuePairs)
        {
            var env = ToEnv(keyValuePairs);
            if (!env.ContainsKey("RL_HARNESS_CAPTURE_COMMIT"))
                env["RL_HARNESS_CAPTURE_COMMIT"] = new string('a', 40);
            if (!MatrixSelectors.Any(env.ContainsKey))
                env["RL_HARNESS_MATRIX"] = "Lasers";
            return HarnessSpec.Parse(k => env.TryGetValue(k, out var v) ? v : null,
                HarnessBootstrap.CatalogWeapons, HarnessBootstrap.CatalogChassis, HarnessBootstrap.CatalogPilots,
                HarnessBootstrap.CatalogShields, () => hasGraphics);
        }

        // One roster side against one reference; a pair given here replaces either.
        private HarnessSpec Roster(params string[] keyValuePairs) => Parse(new[]
        {
            "RL_HARNESS_MATRIX_REFERENCE", "crimson:kiterpilot:lasers",
            "RL_HARNESS_MATRIX_ROSTER", "vanguard:aggressorpilot:lasers",
        }.Concat(keyValuePairs).ToArray());

        private static string Label(HarnessSpec spec) => MatrixLane.RosterBlockLabel(spec.matrixReference,
            spec.matrixRoster[0], spec.matrixKitsOff, spec.matrixEnemies, spec.matrixReferenceBreakOffSet,
            spec.matrixReferenceBreakOff);

        private static Dictionary<string, string> ToEnv(string[] keyValuePairs)
        {
            var env = new Dictionary<string, string>();
            for (var i = 0; i < keyValuePairs.Length; i += 2) env[keyValuePairs[i]] = keyValuePairs[i + 1];
            return env;
        }

        [Test]
        public void MatrixWeapons_ResolveInAnyCase_AndAllMeansTheCatalog()
        {
            var pair = Parse("RL_HARNESS_MATRIX", "lasers, Missiles");
            CollectionAssert.AreEqual(new[] { "Lasers", "Missiles" }, pair.matrixWeapons.Select(weapon => weapon.name));
            CollectionAssert.AreEqual(HarnessSeeds.HeldOutSeeds, pair.seeds);
            Assert.AreEqual(MatrixProbe.ProbeName, pair.probes.Single().name);

            CollectionAssert.AreEqual(HarnessBootstrap.CatalogWeapons(), Parse("RL_HARNESS_MATRIX", "ALL").matrixWeapons);
            Assert.IsEmpty(Parse("RL_HARNESS_PROBES", "").probes);
        }

        [Test]
        public void MatrixRoster_ParsesAReferenceAndEachRosterSide()
        {
            var plain = Roster("RL_HARNESS_SEEDS", "3001");
            Assert.AreEqual("matrix-custom", plain.tag);
            Assert.AreEqual("Crimson-KiterPilot-Lasers_vs_Vanguard-AggressorPilot-Lasers", Label(plain));

            var sides = Roster("RL_HARNESS_MATRIX_ROSTER", "nightshade:orbiterpilot:turbolasers, " +
                "vanguard:aggressorpilot:lasers:default_shield, crimson:kiterpilot:lasers:28/3.5/0, crimson:kiterpilot:lasers:28/3/0");
            CollectionAssert.AreEqual(new[]
            {
                "Nightshade-OrbiterPilot-TurboLasers", "Vanguard-AggressorPilot-Lasers-Default_Shield",
                "Crimson-KiterPilot-Lasers-S28_3.5_0", "Crimson-KiterPilot-Lasers-S28_3_0",
            }, sides.matrixRoster.Select(side => side.Label));

            var options = Roster("RL_HARNESS_SEEDS", "3001", "RL_HARNESS_MATRIX_KITS", "off",
                "RL_HARNESS_MATRIX_ENEMIES", "3", "RL_HARNESS_MATRIX_REFERENCE_BREAKOFF", "0");
            Assert.AreEqual("matrix-kitsoff-custom", options.tag);
            Assert.AreEqual(Label(plain) + "_kitsoff_x3_bo0", Label(options));
        }

        [Test]
        public void MatrixPairSharesOnePoseAndTheOddEpisodeOnlySwapsSides()
        {
            Assert.IsFalse(MatrixLane.SidesSwapped(0));
            Assert.IsTrue(MatrixLane.SidesSwapped(1));
            Assert.AreEqual(0, MatrixLane.PoseIndex(0));
            Assert.AreEqual(MatrixLane.PoseIndex(0), MatrixLane.PoseIndex(1));
            Assert.AreEqual(MatrixLane.PoseIndex(2), MatrixLane.PoseIndex(3));
            Assert.AreNotEqual(MatrixLane.PoseIndex(1), MatrixLane.PoseIndex(2));

            var spec = EpisodeSpec.Default;
            spec.runSeed = 3001;
            var first = EpisodePoses.Derive(in spec, MatrixLane.PoseIndex(0), Vector2.zero);
            var swapped = EpisodePoses.Derive(in spec, MatrixLane.PoseIndex(1), Vector2.zero);
            var next = EpisodePoses.Derive(in spec, MatrixLane.PoseIndex(2), Vector2.zero);
            Assert.AreEqual(first.agentPos, swapped.agentPos);
            Assert.AreEqual(first.baselinePos, swapped.baselinePos);
            Assert.AreEqual(first.agentRotDeg, swapped.agentRotDeg);
            Assert.AreNotEqual(first.agentPos, next.agentPos);
        }

        [Test]
        public void ExtraEnemies_SitOnTheBaselineCircleFacingTheReference()
        {
            var reference = new Vector2(3f, -5f);
            var baseline = new Vector2(11f, 1f);
            var plus = EpisodePoses.ExtraOnBaselineCircle(reference, baseline, 0);
            var minus = EpisodePoses.ExtraOnBaselineCircle(reference, baseline, 1);
            var radius = (baseline - reference).magnitude;

            Assert.AreNotEqual(plus.pos, minus.pos);
            Assert.AreNotEqual(plus.pos, baseline);
            Assert.AreNotEqual(minus.pos, baseline);
            Assert.AreEqual(radius, (plus.pos - reference).magnitude, 1e-4f);
            Assert.AreEqual(radius, (minus.pos - reference).magnitude, 1e-4f);
            Assert.AreEqual(EpisodePoses.ExtraEnemyOffsetDeg,
                Vector2.Angle(baseline - reference, plus.pos - reference), 1e-3f);
            Assert.AreEqual(EpisodePoses.ExtraEnemyOffsetDeg,
                Vector2.Angle(baseline - reference, minus.pos - reference), 1e-3f);
            Assert.AreEqual(1f, Vector2.Dot(ForwardOf(plus.rotDeg), (reference - plus.pos).normalized), 1e-4f);
            Assert.AreEqual(1f, Vector2.Dot(ForwardOf(minus.rotDeg), (reference - minus.pos).normalized), 1e-4f);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                EpisodePoses.ExtraOnBaselineCircle(reference, baseline, 2));
        }

        private static Vector2 ForwardOf(float rotDeg) =>
            new(-Mathf.Sin(rotDeg * Mathf.Deg2Rad), Mathf.Cos(rotDeg * Mathf.Deg2Rad));

        [Test]
        public void GarbageValues_ThrowAtTheBoundaryInsteadOfBeingIgnored()
        {
            foreach (var env in new[]
                     {
                         new[] { "RL_HARNESS_LANE", "film" },
                         new[] { "RL_HARNESS_EPISODES_PER_SEED", "abc" },
                         new[] { "RL_HARNESS_EPISODES_PER_SEED", "0" },
                         new[] { "RL_HARNESS_SEEDS", "1001,oops" },
                         new[] { "RL_HARNESS_PROBES", "gate" },
                         new[] { "RL_HARNESS_PROBES", "matrix(x=5)" },
                         new[] { "RL_HARNESS_PROBES", "matrix,matrix" },
                         new[] { "RL_HARNESS_PROBES", "matrix(" },
                         new[] { "RL_HARNESS_PROBES", "matrix)" },
                         new[] { "RL_HARNESS_MATRIX", null },
                         new[] { "RL_HARNESS_MATRIX", "" },
                         new[] { "RL_HARNESS_MATRIX", "Lasers,Laser" },
                         new[] { "RL_HARNESS_MATRIX", "Lasers,Lasers" },
                         new[] { "RL_HARNESS_MATRIX", "all,Lasers" },
                         new[] { "RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers" },
                         new[] { "RL_HARNESS_MATRIX_ROSTER", "Crimson:KiterPilot:Lasers" },
                         new[] { "RL_HARNESS_MATRIX_ENEMIES", "2" },
                         new[] { "RL_HARNESS_MATRIX_REFERENCE_BREAKOFF", "50" },
                         new[] { "RL_HARNESS_MATRIX", "Lasers", "RL_HARNESS_MATRIX_KITS", "off" },
                         new[] { "RL_HARNESS_MATRIX", "Lasers", "RL_HARNESS_MATRIX_ENEMIES", "3" },
                     })
                Assert.Throws<ArgumentException>(() => Parse(env), string.Join(" ", env));

            var misspelt = Assert.Throws<ArgumentException>(() => Parse("RL_HARNESS_MATRIX", "Nope"));
            foreach (var weapon in HarnessBootstrap.CatalogWeapons())
                StringAssert.Contains(weapon.name, misspelt.Message);
        }

        [TestCase("RL_HARNESS_MATRIX", "Lasers")]
        [TestCase("RL_HARNESS_MATRIX_ROSTER", "Crimson:KiterPilot:Lasers, crimson:kiterpilot:lasers")]
        [TestCase("RL_HARNESS_MATRIX_ROSTER", "Crimson:KiterPilot:Lasers:32/2/10, crimson:kiterpilot:lasers:32/2/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Nope:KiterPilot:Lasers")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:NopePilot:Lasers")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Nope")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:Nope")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:Default_Shield:Extra")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:32/2")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:32/2/10/1")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:32/nope/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:NaN/2/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:Infinity/2/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:0/2/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:32/-1/10")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE", "Crimson:KiterPilot:Lasers:32/2/-1")]
        [TestCase("RL_HARNESS_MATRIX_KITS", "no")]
        [TestCase("RL_HARNESS_MATRIX_ENEMIES", "0")]
        [TestCase("RL_HARNESS_MATRIX_ENEMIES", "4")]
        [TestCase("RL_HARNESS_MATRIX_ENEMIES", "2.5")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE_BREAKOFF", "-0.1")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE_BREAKOFF", "101")]
        [TestCase("RL_HARNESS_MATRIX_REFERENCE_BREAKOFF", "NaN")]
        public void GarbageRosterValue_ThrowsAtTheBoundary(string name, string value) =>
            Assert.Throws<ArgumentException>(() => Roster(name, value));

        [Test]
        public void RecordGrammar_OffAllAndIndices()
        {
            Assert.IsFalse(Parse(false, "RL_HARNESS_CAPTURE_COMMIT", null).record.enabled);
            Assert.IsFalse(Parse("RL_HARNESS_RECORD", "").record.enabled);

            var all = Parse("RL_HARNESS_RECORD", "all");
            Assert.IsTrue(all.record.Records(0) && all.record.Records(4));
            Assert.AreEqual(HarnessSpec.DefaultRecordEvery, all.record.everyFixedSteps);
            Assert.IsTrue(all.Presentation);

            var custom = Parse("RL_HARNESS_EPISODES_PER_SEED", "5", "RL_HARNESS_RECORD", "0,2",
                "RL_HARNESS_RECORD_SIZE", "1280x720", "RL_HARNESS_RECORD_EVERY", "3", "RL_HARNESS_GIZMOS", "STEERING");
            CollectionAssert.AreEqual(new[] { 0, 2 }, Enumerable.Range(0, 5).Where(custom.record.Records));
            Assert.AreEqual((1280, 720, 3), (custom.record.width, custom.record.height, custom.record.everyFixedSteps));
            Assert.AreEqual(GizmoCaptureProfile.Steering, custom.gizmoProfile);
            Assert.IsFalse(custom.Presentation, "gizmo footage draws colliders, not presentation meshes");
        }

        [TestCase("RL_HARNESS_CAPTURE_COMMIT", null)]
        [TestCase("RL_HARNESS_CAPTURE_COMMIT", "not-a-sha")]
        [TestCase("RL_HARNESS_RECORD", "garbage")]
        [TestCase("RL_HARNESS_RECORD", "0,0")]
        [TestCase("RL_HARNESS_RECORD", "3")]
        [TestCase("RL_HARNESS_RECORD_SIZE", "961x540")]
        [TestCase("RL_HARNESS_RECORD_SIZE", "960")]
        [TestCase("RL_HARNESS_RECORD_EVERY", "0")]
        [TestCase("RL_HARNESS_GIZMOS", "heatmap")]
        public void GarbageRecordValue_ThrowsAtTheBoundary(string name, string value) =>
            Assert.Throws<ArgumentException>(() =>
                Parse("RL_HARNESS_EPISODES_PER_SEED", "3", "RL_HARNESS_RECORD", "all", name, value));

        [Test]
        public void ARecordingNobodyCouldSee_ThrowsAtTheBoundary()
        {
            Assert.Throws<ArgumentException>(() => Parse(false, "RL_HARNESS_RECORD", "all"), "no graphics device");
            Assert.Throws<ArgumentException>(() => Parse("RL_HARNESS_GIZMOS", "steering"), "gizmos with nothing recorded");
        }
    }
}
#endif
