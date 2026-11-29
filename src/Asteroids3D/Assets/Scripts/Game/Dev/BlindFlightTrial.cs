using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AI.Navigation.Flight;
using Game.Runs;
using UnityEngine;

namespace Game.Dev
{
    [Serializable]
    public struct BlindTrialRow
    {
        public string endedUtc;
        public string trialId;
        public int runNumber;
        public string arm;
        public string outcome;
        public int sectorsCleared;
        public int kills;
        public float secondsSurvived;
        public List<string> factions;
    }

    /// <summary>
    /// Runs a blind A/B trial across full runs without displaying which flight controller is active.
    /// Draws balanced shuffled pairs (one Deterministic, one Mpc per pair) and seals each completed run
    /// into a JSONL log beside the run records for post-session reveal.
    /// </summary>
    public sealed class BlindFlightTrial
    {
        public const string FileName = "blind-ab.jsonl";

        private readonly string logPath;
        private readonly string trialId;
        private readonly System.Random rng;
        private readonly Queue<FlightControllerMode> bag = new();

        private int runNumber;
        private FlightControllerMode currentArm;
        private bool runActive;

        public string LogPath => logPath;
        public int RunNumber => runNumber;

        public BlindFlightTrial(string runRecordsPath, int? seed = null)
        {
            var folder = Path.GetDirectoryName(runRecordsPath);
            logPath = Path.Combine(string.IsNullOrEmpty(folder) ? "." : folder, FileName);
            trialId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        /// <summary>Draws the next arm from a shuffled balanced pair and activates it silently.</summary>
        public FlightControllerMode BeginRun()
        {
            if (bag.Count == 0)
            {
                if (rng.Next(2) == 0)
                {
                    bag.Enqueue(FlightControllerMode.Deterministic);
                    bag.Enqueue(FlightControllerMode.Mpc);
                }
                else
                {
                    bag.Enqueue(FlightControllerMode.Mpc);
                    bag.Enqueue(FlightControllerMode.Deterministic);
                }
            }

            currentArm = bag.Dequeue();
            runNumber++;
            runActive = true;
            FlightControllerPolicy.ActiveMode = currentArm;
            return currentArm;
        }

        public bool RecordRun(DateTime endedUtc, string outcome, int sectorsCleared, int kills,
            float secondsSurvived, IReadOnlyList<string> factions)
        {
            if (!runActive) return false;
            runActive = false;

            var row = new BlindTrialRow
            {
                endedUtc = endedUtc.ToString(RunRecord.EndedUtcFormat, CultureInfo.InvariantCulture),
                trialId = trialId,
                runNumber = runNumber,
                arm = currentArm == FlightControllerMode.Deterministic ? "deterministic" : "mpc",
                outcome = outcome,
                sectorsCleared = sectorsCleared,
                kills = kills,
                secondsSurvived = secondsSurvived,
                factions = factions != null ? new List<string>(factions) : new List<string>(),
            };

            try
            {
                var dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.AppendAllText(logPath, JsonUtility.ToJson(row) + "\n");
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"Blind A/B trial row not written to '{logPath}': {e.Message}");
                return false;
            }
        }
    }
}
