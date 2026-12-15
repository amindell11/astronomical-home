using System;
using System.IO;
using Game.Dev;
using Game.Preview;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Builds the StandaloneWindows64 player from Build Settings scenes and project-wide Player Settings.
    /// An active custom build profile is switched to the platform profile first, and stays switched:
    /// its player-settings copy would replace those settings.
    /// scripts/build_game_player.ps1 names the output folder and supplies the optional evidence setup.
    /// </summary>
    public static class GamePlayerBuild
    {
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            string outDir = null;
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-gameBuildDir")
                    outDir = args[i + 1];
            }

            if (string.IsNullOrWhiteSpace(outDir))
                throw new ArgumentException("-gameBuildDir <dir> is required. Run scripts/build_game_player.ps1.");

            var evidence = ReadEvidence(args);
            var activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile != null)
            {
                BuildProfile.SetActiveBuildProfile(null);
                Debug.Log($"[GamePlayerBuild] switched the active build profile from '{activeProfile.name}' to the platform profile");
            }

            Directory.CreateDirectory(outDir);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = Path.Combine(outDir, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = Array.IndexOf(args, "-gameLiveUpdate") >= 0 ? BuildOptions.Development : BuildOptions.None,
            };

            var summary = BuildPipeline.BuildPlayer(options).summary;
            Debug.Log($"[GamePlayerBuild] result={summary.result} options={options.options} out={options.locationPathName} size={summary.totalSize} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"Game player build failed: result={summary.result} errors={summary.totalErrors}");

            if (evidence == null) return;
            var dataFolder = Path.GetFileNameWithoutExtension(options.locationPathName) + "_Data";
            var evidencePath = Path.Combine(outDir, dataFolder, "StreamingAssets", EvidenceSetup.FileName);
            File.WriteAllText(evidencePath, JsonUtility.ToJson(evidence));
        }

        private static EvidenceSetup ReadEvidence(string[] args)
        {
            var index = Array.IndexOf(args, "-gameEvidenceConfig");
            if (index < 0) return null;
            if (index + 1 == args.Length)
                throw new ArgumentException("-gameEvidenceConfig requires the build config path.");

            var path = args[index + 1];
            var config = JsonUtility.FromJson<EvidenceBuildConfig>(File.ReadAllText(path));
            var evidence = config?.evidence ?? throw new ArgumentException($"Evidence setup is missing from '{path}'.");
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            if (!host)
                throw new InvalidOperationException($"GameHost prefab not found at '{PreviewHostBootstrap.GameHostPath}'.");
            evidence.Validate(host);
            return evidence;
        }

        [Serializable]
        private sealed class EvidenceBuildConfig
        {
            public EvidenceSetup evidence;
        }
    }
}
