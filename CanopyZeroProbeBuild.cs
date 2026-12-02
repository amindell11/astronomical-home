using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Scratch.CanopyZeroProbe
{
    /// <summary>
    /// Builds the Development StandaloneWindows64 player that carries the canopy zero
    /// timing probe. An active custom build profile is switched to the platform profile
    /// first, because that profile's player-settings copy would hide the product name
    /// and frame-timing flag. Those PlayerSettings are put back, the profile is
    /// restored, and the same two values are written again.
    /// </summary>
    public static class CanopyZeroProbeBuild
    {
        private const string Flag = "-canopyProbeBuildDir";
        private const string ProbeProductName = "AndromedaCanopyZeroProbe";

        public static void Build()
        {
            var outDir = Arg(Environment.GetCommandLineArgs(), Flag);
            if (string.IsNullOrWhiteSpace(outDir))
                throw new ArgumentException("-canopyProbeBuildDir <dir> is required.");

            var previousProfile = BuildProfile.GetActiveBuildProfile();
            if (previousProfile != null)
            {
                BuildProfile.SetActiveBuildProfile(null);
                Debug.Log($"[CanopyZeroProbeBuild] switched the active build profile from '{previousProfile.name}' to the platform profile");
            }

            var previousName = PlayerSettings.productName;
            var previousTiming = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.productName = ProbeProductName;
                PlayerSettings.enableFrameTimingStats = true;
                Directory.CreateDirectory(outDir);
                var options = new BuildPlayerOptions
                {
                    scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                    locationPathName = Path.Combine(outDir, PlayerSettings.productName + ".exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development,
                };
                if (options.scenes == null || options.scenes.Length == 0)
                    throw new InvalidOperationException("Canopy zero probe build has no enabled scenes.");

                var summary = BuildPipeline.BuildPlayer(options).summary;
                Debug.Log($"[CanopyZeroProbeBuild] result={summary.result} out={options.locationPathName} size={summary.totalSize} errors={summary.totalErrors} warnings={summary.totalWarnings}");
                if (summary.result != BuildResult.Succeeded)
                    throw new Exception($"Canopy zero probe player build failed: result={summary.result} errors={summary.totalErrors}");
            }
            finally
            {
                PlayerSettings.productName = previousName;
                PlayerSettings.enableFrameTimingStats = previousTiming;
                if (previousProfile != null)
                    BuildProfile.SetActiveBuildProfile(previousProfile);
                PlayerSettings.productName = previousName;
                PlayerSettings.enableFrameTimingStats = previousTiming;
                Debug.Log($"[CanopyZeroProbeBuild] restored product='{PlayerSettings.productName}' frameTiming={PlayerSettings.enableFrameTimingStats}");
            }
        }

        private static string Arg(string[] args, string flag)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == flag) return args[i + 1];
            return null;
        }
    }
}
