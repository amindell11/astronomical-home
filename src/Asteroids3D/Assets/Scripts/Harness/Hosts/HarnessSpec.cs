using Capture.Views;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AI;
using System.Text.RegularExpressions;
using Combat.Weapons;
using Ships;
using Ships.Loadout;
using Harness.Probes;

namespace Harness.Hosts
{
    /// <summary>Which lane client the host runs; every other axis of a harness run is a spec field.</summary>
    public enum HarnessLane { Matrix }

    /// <summary>The recording axis, parsed once at the batch boundary. Off by default; enabled records every episode (<see cref="all"/>) or the listed per-block indices. Carried into play mode as a serialized field on the spec.</summary>
    [Serializable]
    public struct RecordPlan
    {
        public bool enabled;
        public bool all;
        public int[] episodes;
        public int width;
        public int height;
        public int everyFixedSteps;

        public bool Records(int episode) =>
            enabled && (all || (episodes != null && Array.IndexOf(episodes, episode) >= 0));
    }

    [Serializable]
    public struct ProbeSpec
    {
        public string name;

        public static ProbeSpec Named(string name) => new() { name = name };
    }

    /// <summary>A harness run's fully-resolved configuration, parsed from the environment ONCE at the batch boundary — before play mode — so a malformed value fails there instead of inside a running episode loop. Carried into play mode as a serialized field on <see cref="HarnessHost"/>.</summary>
    [Serializable]
    public sealed class HarnessSpec
    {
        public const string MatrixLaneToken = "matrix";
        public const string RecordAllToken = "all";
        public const int DefaultEpisodesPerSeed = 5;
        public const int DefaultRecordWidth = 960;
        public const int DefaultRecordHeight = 540;
        public const int DefaultRecordEvery = 5;

        public HarnessLane lane;
        public int[] seeds;
        public string tag;
        public int episodesPerSeed;
        public ProbeSpec[] probes;
        public GizmoCaptureProfile gizmoProfile;
        public RecordPlan record;
        public string captureCommit;
        public string outDir;
        /// <summary>Weapon-pair mode: the weapon prefabs. Each unordered pair, a weapon against itself included, is one block.</summary>
        public WeaponComponent[] matrixWeapons;
        /// <summary>Roster mode: the fixed side. Weapon-pair mode leaves it unset.</summary>
        public MatrixSide matrixReference;
        /// <summary>Roster mode: one block per entry, fought as side B against <see cref="matrixReference"/>.</summary>
        public MatrixSide[] matrixRoster;
        /// <summary>Roster mode: both flights hold the keystone off.</summary>
        public bool matrixKitsOff;
        /// <summary>Matrix lane, roster mode: copies of the roster ship in the block, 1 to 3.</summary>
        public int matrixEnemies;
        /// <summary>Matrix lane, roster mode: <see cref="matrixReferenceBreakOff"/> is the shield % under which the reference pilot breaks off, with no range. Unset leaves the authored settings; 0 is a legal value, so the flag is the presence bit.</summary>
        public bool matrixReferenceBreakOffSet;
        public float matrixReferenceBreakOff;

        /// <summary>Visuals and audio exist iff the session records plain footage — profile rule: GizmoCaptureProfiles.PresentationFor.</summary>
        public bool Presentation => record.enabled && GizmoCaptureProfiles.PresentationFor(gizmoProfile);

        private static readonly (string name, string replacement)[] RetiredNames =
        {
            ("RL_EVAL_SEEDS", "RL_HARNESS_SEEDS"),
            ("RL_EVAL_EPISODES_PER_SEED", "RL_HARNESS_EPISODES_PER_SEED"),
            ("RL_EVAL_PROBES", "RL_HARNESS_PROBES"),
            ("RL_EVAL_OUT_DIR", "RL_HARNESS_OUT_DIR"),
        };

        // A stale script setting one of these must not run a matrix in its place.
        private static readonly string[] RemovedNames =
        {
            "RL_EVAL_ONNX", "RL_EVAL_DENSITY", "RL_EVAL_OPPONENT",
            "RL_HARNESS_ONNX", "RL_HARNESS_OPPONENT", "RL_HARNESS_DENSITY", "RL_HARNESS_BUNDLE",
            "RL_HARNESS_SENTENCE", "RL_HARNESS_DUEL", "RL_HARNESS_PAINTERS",
        };

        private static readonly string[] RosterOnlyNames =
        {
            "RL_HARNESS_MATRIX_KITS", "RL_HARNESS_MATRIX_ENEMIES", "RL_HARNESS_MATRIX_REFERENCE_BREAKOFF",
        };

        // Graphics detection is injected for tests.
        public static HarnessSpec Parse(Func<string, string> getEnv, Func<IReadOnlyList<WeaponComponent>> catalogWeapons,
            Func<IReadOnlyList<Ship>> catalogChassis, Func<IReadOnlyList<AIFlight>> catalogPilots,
            Func<IReadOnlyList<ShieldModule>> catalogShields, Func<bool> hasGraphicsDevice)
        {
            ThrowOnRetiredNames(getEnv);
            var lane = ParseLane(getEnv("RL_HARNESS_LANE"));
            var matrix = getEnv("RL_HARNESS_MATRIX");
            var matrixReference = getEnv("RL_HARNESS_MATRIX_REFERENCE");
            var matrixRoster = getEnv("RL_HARNESS_MATRIX_ROSTER");
            var matrixKits = getEnv("RL_HARNESS_MATRIX_KITS");
            var matrixEnemies = getEnv("RL_HARNESS_MATRIX_ENEMIES");
            var matrixBreakOff = getEnv("RL_HARNESS_MATRIX_REFERENCE_BREAKOFF");
            if (matrix != null
                    ? matrixReference != null || matrixRoster != null
                    : matrixReference == null || matrixRoster == null)
                throw new ArgumentException(
                    "The matrix lane needs either RL_HARNESS_MATRIX, or RL_HARNESS_MATRIX_REFERENCE with RL_HARNESS_MATRIX_ROSTER.");
            if (matrix != null && Array.Find(RosterOnlyNames, name => getEnv(name) != null) is { } rosterOnly)
                throw new ArgumentException(
                    $"{rosterOnly} is valid only with RL_HARNESS_MATRIX_REFERENCE and RL_HARNESS_MATRIX_ROSTER.");
            var spec = new HarnessSpec
            {
                lane = lane,
                episodesPerSeed = ParseCount(getEnv, "RL_HARNESS_EPISODES_PER_SEED", DefaultEpisodesPerSeed),
                probes = ParseProbes(getEnv("RL_HARNESS_PROBES")),
                gizmoProfile = ParseGizmoProfile(getEnv("RL_HARNESS_GIZMOS")),
                outDir = getEnv("RL_HARNESS_OUT_DIR"),
            };
            spec.seeds = ParseSeeds(getEnv("RL_HARNESS_SEEDS"), out var tag);
            if (matrix != null)
            {
                spec.matrixWeapons = ParseWeapons(matrix, catalogWeapons());
                spec.tag = "matrix-" + tag;
            }
            else
            {
                if (matrixKits != null && !Matches(matrixKits, "off"))
                    throw new ArgumentException($"RL_HARNESS_MATRIX_KITS='{matrixKits}' is not \"off\".");
                var chassis = catalogChassis();
                var pilots = catalogPilots();
                var weapons = catalogWeapons();
                var shields = catalogShields();
                MatrixSide Side(string variable, string token) =>
                    ParseSide(variable, token.Trim(), chassis, pilots, weapons, shields);
                spec.matrixReference = Side("RL_HARNESS_MATRIX_REFERENCE", matrixReference);
                spec.matrixRoster = ParseRoster(matrixRoster, Side);
                spec.matrixKitsOff = matrixKits != null;
                spec.matrixEnemies = matrixEnemies == null
                    ? 1 : ParseCount("RL_HARNESS_MATRIX_ENEMIES", matrixEnemies, max: 3);
                spec.matrixReferenceBreakOffSet = matrixBreakOff != null;
                if (spec.matrixReferenceBreakOffSet)
                    spec.matrixReferenceBreakOff = ParseBreakOff(matrixBreakOff);
                spec.tag = (spec.matrixKitsOff ? "matrix-kitsoff-" : "matrix-") + tag;
            }
            spec.record = ParseRecord(getEnv, spec.episodesPerSeed, hasGraphicsDevice);
            if (spec.record.enabled)
            {
                spec.captureCommit = getEnv("RL_HARNESS_CAPTURE_COMMIT");
                if (spec.captureCommit == null || !Regex.IsMatch(spec.captureCommit, "^[0-9a-fA-F]{40}$"))
                    throw new ArgumentException("RL_HARNESS_CAPTURE_COMMIT must name the launcher's 40-character hexadecimal SHA when recording.");
            }
            else if (spec.gizmoProfile != GizmoCaptureProfile.None)
                throw new ArgumentException("RL_HARNESS_GIZMOS needs RL_HARNESS_RECORD to select filmed episodes.");
            return spec;
        }

        private static HarnessLane ParseLane(string value)
        {
            if (string.IsNullOrEmpty(value) || Matches(value, MatrixLaneToken)) return HarnessLane.Matrix;
            throw new ArgumentException($"RL_HARNESS_LANE='{value}' is not \"{MatrixLaneToken}\".");
        }

        private static GizmoCaptureProfile ParseGizmoProfile(string value)
        {
            if (string.IsNullOrEmpty(value)) return GizmoCaptureProfile.None;
            if (Matches(value, "steering")) return GizmoCaptureProfile.Steering;
            if (Matches(value, "combat")) return GizmoCaptureProfile.Combat;
            if (Matches(value, "everything")) return GizmoCaptureProfile.Everything;
            throw new ArgumentException(
                $"RL_HARNESS_GIZMOS='{value}' is not a capture profile (steering, combat, everything).");
        }

        private static RecordPlan ParseRecord(Func<string, string> getEnv, int episodesPerSeed,
            Func<bool> hasGraphicsDevice)
        {
            var plan = new RecordPlan
            {
                width = DefaultRecordWidth,
                height = DefaultRecordHeight,
                everyFixedSteps = DefaultRecordEvery,
            };
            var value = getEnv("RL_HARNESS_RECORD");
            if (string.IsNullOrEmpty(value)) return plan;

            plan.enabled = true;
            if (Matches(value, RecordAllToken)) plan.all = true;
            else plan.episodes = ParseRecordIndices(value, episodesPerSeed);

            ParseRecordSize(getEnv("RL_HARNESS_RECORD_SIZE"), ref plan);
            plan.everyFixedSteps = ParseCount(getEnv, "RL_HARNESS_RECORD_EVERY", DefaultRecordEvery);

            // Offscreen capture needs a real camera render; -nographics leaves the device Null and would film nothing.
            if (!hasGraphicsDevice())
                throw new ArgumentException(
                    "RL_HARNESS_RECORD needs a graphics device — the batch child must drop -nographics for a recording run.");
            return plan;
        }

        private static int[] ParseRecordIndices(string value, int episodesPerSeed)
        {
            var indices = new List<int>();
            foreach (var raw in value.Split(','))
            {
                var text = raw.Trim();
                if (text.Length == 0) continue;
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index < 0)
                    throw new ArgumentException(
                        $"RL_HARNESS_RECORD='{value}': '{text}' is not \"all\" or a non-negative episode index.");
                if (index >= episodesPerSeed)
                    throw new ArgumentException(
                        $"RL_HARNESS_RECORD index {index} is out of range for {episodesPerSeed} episodes/seed.");
                if (indices.Contains(index))
                    throw new ArgumentException($"RL_HARNESS_RECORD='{value}': duplicate episode index {index}.");
                indices.Add(index);
            }
            if (indices.Count == 0)
                throw new ArgumentException(
                    $"RL_HARNESS_RECORD='{value}' selected no episodes; use \"all\" or comma-separated indices.");
            return indices.ToArray();
        }

        private static void ParseRecordSize(string value, ref RecordPlan plan)
        {
            if (string.IsNullOrEmpty(value)) return;
            var parts = value.Split('x', 'X');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height))
                throw new ArgumentException($"RL_HARNESS_RECORD_SIZE='{value}' is not \"WxH\".");
            if (width <= 0 || height <= 0 || width % 2 != 0 || height % 2 != 0)
                throw new ArgumentException($"RL_HARNESS_RECORD_SIZE='{value}' must be positive and even (yuv420p).");
            plan.width = width;
            plan.height = height;
        }

        private static int ParseCount(Func<string, string> getEnv, string variable, int fallback)
        {
            var value = getEnv(variable);
            return string.IsNullOrEmpty(value) ? fallback : ParseCount(variable, value, int.MaxValue);
        }

        private static int ParseCount(string variable, string value, int max)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
                || count < 1 || count > max)
                throw new ArgumentException($"{variable}='{value}' is not a whole number from 1 to {max}.");
            return count;
        }

        /// <summary>Grammar: "all" (the item catalog's weapons, in catalog order) or comma-separated distinct catalog weapon names.</summary>
        private static WeaponComponent[] ParseWeapons(string token, IReadOnlyList<WeaponComponent> catalogWeapons)
        {
            const string variable = "RL_HARNESS_MATRIX";
            if (Matches(token, "all")) return catalogWeapons.ToArray();
            var weapons = new List<WeaponComponent>();
            foreach (var raw in token.Split(','))
            {
                var name = raw.Trim();
                if (name.Length == 0) continue;
                var weapon = ResolveNamed(variable, token, name, catalogWeapons);
                if (weapons.Contains(weapon))
                    throw new ArgumentException($"{variable}='{token}': duplicate weapon '{name}'.");
                weapons.Add(weapon);
            }
            if (weapons.Count == 0)
                throw new ArgumentException(
                    $"{variable}='{token}' selected no weapons; use \"all\" or comma-separated weapon names.");
            return weapons.ToArray();
        }

        private static MatrixSide ParseSide(string variable, string token, IReadOnlyList<Ship> chassis,
            IReadOnlyList<AIFlight> pilots, IReadOnlyList<WeaponComponent> weapons,
            IReadOnlyList<ShieldModule> shields)
        {
            var parts = token.Split(':');
            if (parts.Length < 3 || parts.Length > 4)
                throw new ArgumentException($"{variable}='{token}' is not Chassis:Pilot:Weapon[:Shield].");
            var side = new MatrixSide
            {
                chassis = ResolveNamed(variable, token, parts[0].Trim(), chassis),
                pilot = ResolveNamed(variable, token, parts[1].Trim(), pilots),
                weapon = ResolveNamed(variable, token, parts[2].Trim(), weapons),
            };
            if (parts.Length == 4)
            {
                var fourth = parts[3].Trim();
                if (fourth.Contains("/")) ParseShieldNumbers(variable, token, fourth, ref side);
                else side.shield = ResolveNamed(variable, token, fourth, shields);
            }
            return side;
        }

        private static void ParseShieldNumbers(string variable, string token, string text, ref MatrixSide side)
        {
            var pieces = text.Split('/');
            if (pieces.Length != 3)
                throw new ArgumentException($"{variable}='{token}': '{text}' is not capacity/delay/rate.");
            var capacity = ShieldNumber(variable, token, pieces[0]);
            var delay = ShieldNumber(variable, token, pieces[1]);
            var rate = ShieldNumber(variable, token, pieces[2]);
            if (capacity <= 0f || delay < 0f || rate < 0f)
                throw new ArgumentException(
                    $"{variable}='{token}': '{text}' needs capacity > 0, delay >= 0, rate >= 0.");
            side.shieldNumbers = true;
            side.shieldCapacity = capacity;
            side.shieldDelay = delay;
            side.shieldRate = rate;
        }

        private static float ShieldNumber(string variable, string token, string text)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                || !float.IsFinite(value))
                throw new ArgumentException($"{variable}='{token}': '{text.Trim()}' is not a finite number.");
            return value;
        }

        private static MatrixSide[] ParseRoster(string token, Func<string, string, MatrixSide> parseSide)
        {
            const string variable = "RL_HARNESS_MATRIX_ROSTER";
            var sides = new List<MatrixSide>();
            foreach (var raw in token.Split(','))
            {
                var piece = raw.Trim();
                if (piece.Length == 0) continue;
                var side = parseSide(variable, piece);
                if (sides.Contains(side))
                    throw new ArgumentException($"{variable}='{token}': duplicate side '{piece}'.");
                sides.Add(side);
            }
            if (sides.Count == 0)
                throw new ArgumentException(
                    $"{variable}='{token}' selected no ships; use comma-separated Chassis:Pilot:Weapon[:Shield] tokens.");
            return sides.ToArray();
        }

        private static T ResolveNamed<T>(string variable, string token, string name, IReadOnlyList<T> catalog)
            where T : UnityEngine.Object
        {
            var found = catalog.FirstOrDefault(item => Matches(item.name, name));
            if (!found)
                throw new ArgumentException(
                    $"{variable}='{token}': '{name}' is not one of {string.Join(", ", catalog.Select(item => item.name))}.");
            return found;
        }

        private static float ParseBreakOff(string value)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                || !float.IsFinite(number) || number < 0f || number > 100f)
                throw new ArgumentException(
                    $"RL_HARNESS_MATRIX_REFERENCE_BREAKOFF='{value}' is not a finite number from 0 to 100.");
            return number;
        }

        private static void ThrowOnRetiredNames(Func<string, string> getEnv)
        {
            foreach (var (name, replacement) in RetiredNames)
                if (getEnv(name) != null)
                    throw new ArgumentException($"{name} is retired; set {replacement} instead.");
            foreach (var name in RemovedNames)
                if (getEnv(name) != null)
                    throw new ArgumentException($"{name} was removed; only the matrix lane remains — unset it.");
        }

        private static int[] ParseSeeds(string selector, out string tag)
        {
            try
            {
                return HarnessSeeds.ResolveSeeds(selector, out tag);
            }
            catch (FormatException inner)
            {
                throw new ArgumentException(
                    $"RL_HARNESS_SEEDS='{selector}' is not \"held-out\", \"train\", or a comma-separated seed list.", inner);
            }
        }

        /// <summary>Grammar: comma-separated probe names. Unset selects the matrix probe; "" selects none.</summary>
        private static ProbeSpec[] ParseProbes(string value)
        {
            if (value == null) return new[] { ProbeSpec.Named(MatrixProbe.ProbeName) };
            var entries = new List<ProbeSpec>();
            foreach (var raw in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var entry = ProbeSpec.Named(raw.Trim());
                if (!HarnessProbes.IsRegistered(entry.name))
                    throw new ArgumentException($"RL_HARNESS_PROBES='{value}': '{entry.name}' is not one of {HarnessProbes.RegisteredNames}.");
                if (entries.Contains(entry))
                    throw new ArgumentException($"RL_HARNESS_PROBES='{value}': duplicate probe '{entry.name}'.");
                entries.Add(entry);
            }
            return entries.ToArray();
        }

        private static bool Matches(string token, string keyword) =>
            string.Equals(token, keyword, StringComparison.OrdinalIgnoreCase);
    }
}
