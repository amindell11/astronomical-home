using System;
using System.Collections.Generic;
using System.IO;
using Capture.GameView.Views;
using UnityEditor;
using UnityEngine;

namespace Capture.GameView.Recovery
{
    internal static class CaptureRecoveryJournal
    {
        private static readonly string DirectoryPath = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "Library", "NativeGizmoCapture"));
        private static readonly string JournalPath = Path.Combine(DirectoryPath, "recovery.json");

        private static readonly string RecordingPath = Path.Combine(DirectoryPath, "recording.json");

        public static bool Exists => File.Exists(JournalPath) || File.Exists(RecordingPath);

        public static CaptureRecoveryState Create(GizmoInfo[] gizmos,
            CaptureRecoveryState.GameViewState gameView, bool renderGraphCompatibilityMode,
            bool renderPipelineSettingsDirty)
        {
            var stored = new CaptureRecoveryState.GizmoState[gizmos.Length];
            for (var i = 0; i < gizmos.Length; i++)
            {
                var info = gizmos[i];
                stored[i] = new CaptureRecoveryState.GizmoState
                {
                    index = i,
                    name = info.name,
                    scriptPath = info.script ? AssetDatabase.GetAssetPath(info.script) : "",
                    gizmoEnabled = info.gizmoEnabled,
                    iconEnabled = info.iconEnabled,
                };
            }

            return new CaptureRecoveryState
            {
                unityVersion = Application.unityVersion,
                runInBackground = Application.runInBackground,
                renderGraphCompatibilityMode = renderGraphCompatibilityMode,
                renderPipelineSettingsDirty = renderPipelineSettingsDirty,
                gameView = gameView,
                gizmos = stored,
            };
        }

        public static void Write(CaptureRecoveryState state) => WriteJson(JournalPath, state);

        public static void WriteRecording(RecordingRecoveryState state) => WriteJson(RecordingPath, state);

        private static void WriteJson(string path, object state)
        {
            Directory.CreateDirectory(DirectoryPath);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(state, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public static void DeleteRecording()
        {
            if (File.Exists(RecordingPath)) File.Delete(RecordingPath);
        }

        public static void RestoreRecording(RecordingRecoveryState state)
        {
            AttemptAll("Game View recording recovery failed; journal retained.",
                () => Application.runInBackground = state.runInBackground,
                () => new UnityGameViewAdapter().Restore(state.gameView));
            DeleteRecording();
        }

        public static void Delete()
        {
            if (File.Exists(JournalPath)) File.Delete(JournalPath);
        }

        public static void Recover()
        {
            if (File.Exists(RecordingPath))
            {
                var recording = JsonUtility.FromJson<RecordingRecoveryState>(File.ReadAllText(RecordingPath));
                if (recording == null || recording.unityVersion != UnityGameViewAdapter.ExpectedUnityVersion)
                    throw new InvalidDataException("Game View recording journal targets a different Unity version.");
                RestoreRecording(recording);
            }
            if (!File.Exists(JournalPath)) return;
            var state = JsonUtility.FromJson<CaptureRecoveryState>(File.ReadAllText(JournalPath));
            if (state == null || state.unityVersion != UnityGameViewAdapter.ExpectedUnityVersion)
                throw new InvalidDataException(
                    $"Native gizmo capture recovery journal targets Unity '{state?.unityVersion}', expected {UnityGameViewAdapter.ExpectedUnityVersion}.");

            AttemptAll("Native gizmo capture recovery was incomplete; journal retained.",
                () => Application.runInBackground = state.runInBackground,
                () => RestoreGizmos(state.gizmos),
                () => new UnityGameViewAdapter().Restore(state.gameView),
                () => PresentationSettings.Restore(state),
                () => UrpGizmoCaptureAdapter.Restore(state.renderGraphCompatibilityMode),
                () => UrpGizmoCaptureAdapter.RestoreGlobalSettingsDirtyState(state.renderPipelineSettingsDirty));
            Delete();
        }

        internal static void RestoreGizmos(CaptureRecoveryState.GizmoState[] stored)
        {
            var current = GizmoUtility.GetGizmoInfo();
            foreach (var saved in stored)
            {
                var match = Match(current, saved);
                match.gizmoEnabled = saved.gizmoEnabled;
                match.iconEnabled = saved.iconEnabled;
                GizmoUtility.ApplyGizmoInfo(match, false);
            }
        }

        private static GizmoInfo Match(GizmoInfo[] current, CaptureRecoveryState.GizmoState saved)
        {
            if (saved.index >= 0 && saved.index < current.Length && Matches(current[saved.index], saved))
                return current[saved.index];
            foreach (var info in current)
                if (Matches(info, saved))
                    return info;
            throw new InvalidOperationException($"Cannot restore Unity gizmo annotation '{saved.name}'.");
        }

        private static bool Matches(GizmoInfo info, CaptureRecoveryState.GizmoState saved) =>
            info.name == saved.name && (info.script ? AssetDatabase.GetAssetPath(info.script) : "") == saved.scriptPath;

        /// <summary>Runs every step even when one fails, then throws what failed.</summary>
        internal static void AttemptAll(string failureMessage, params Action[] steps)
        {
            var failures = new List<Exception>();
            foreach (var step in steps)
            {
                try { step(); }
                catch (Exception exception) { failures.Add(exception); }
            }
            if (failures.Count > 0) throw new AggregateException(failureMessage, failures);
        }
    }
}
