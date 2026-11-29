using System;
using System.Collections.Generic;
using System.Linq;
using AI.Pilots;
using AI.Plays;
using AI.Tactics;
using Diagnostics;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class WavePlaysTarget : TuningTarget
    {
        private string sendResult;

        public override string Name => "Wave plays";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.FormationLab, PreviewEntry.Combat };

        // Both plays always, so a mid-play drill toggle never shows an uncaptured asset.
        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            Listed(game).Append(ShieldWallAsset()).Append(DrillAsset()).Distinct();

        public override void DrawControls(PreviewHost host)
        {
            EditorGUILayout.HelpBox(
                "Fly the Formation lab entry: an empty Bastion field where no wave comes on its own. " +
                "Turn the drill on, then press \"Send a wave now\"; the wave flies the drill. Turn the gizmo on and watch " +
                "the Scene view beside the Game view. [ and ] halve and double time, \\ restores it.",
                MessageType.None);
            EditorGUI.BeginChangeCheck();
            var drillOn = EditorGUILayout.Toggle("Formation drill", DrillOn());
            if (EditorGUI.EndChangeCheck())
                SetDrill(drillOn);

            EditorGUI.BeginChangeCheck();
            var gizmoOn = EditorGUILayout.Toggle("Wave play gizmo", GizmoView.IsOn(typeof(AI.AICommander), "play"));
            if (EditorGUI.EndChangeCheck())
            {
                GizmoView.SetOn(typeof(AI.AICommander), "play", gizmoOn);
                SceneView.RepaintAll();
            }

            if (!Application.isPlaying) return;
            // Write timeScale only when the slider moves, so a pause stays paused.
            EditorGUI.BeginChangeCheck();
            var speed = EditorGUILayout.Slider("Game speed", Time.timeScale, 0.05f, 1f);
            if (EditorGUI.EndChangeCheck()) Time.timeScale = speed;

            var director = UnityEngine.Object.FindFirstObjectByType<WaveDirector>();
            if (!director)
            {
                EditorGUILayout.LabelField("No wave director in this sector.");
                return;
            }

            if (GUILayout.Button("Send a wave now"))
                sendResult = director.SendWaveNow() ? "wave sent" : "no room for a wave";
            if (sendResult != null)
                EditorGUILayout.LabelField(sendResult);

            var call = director.LatestCall;
            if (call == null || call.Broken)
            {
                EditorGUILayout.LabelField("No wave play running.");
                return;
            }

            var mirror = (call.Mirror < 0 ? "" : "+") + call.Mirror;
            EditorGUILayout.LabelField($"{call.Play.name} · {call.Stage} · mirror {mirror} · minions {call.Flying}");
        }

        private static IEnumerable<ScriptableObject> Listed(GameHost game)
        {
            foreach (var row in game.sessionProfile.run.Sectors)
            {
                if (!row.faction) continue;
                var brain = row.faction.Rival.pilot.GetComponent<ArchetypeBrain>();
                if (!brain) continue;
                var temper = brain.AuthoredTactics;
                if (!temper) continue;
                foreach (var play in temper.plays)
                {
                    if (!play) continue;
                    yield return play;
                }

                yield return temper;
            }
        }

        private const string BastionTemperPath = "Assets/Settings/AI/Tactics/Factions/BastionBulwarkTemper.asset";
        private const string ShieldWallPath = "Assets/Settings/AI/Plays/ShieldWall.asset";
        private const string DrillPath = "Assets/Settings/AI/Plays/FormationDrill.asset";

        private static bool DrillOn()
        {
            var temper = LoadTemper();
            return temper.plays.Length == 1 && temper.plays[0] as FormationDrill != null;
        }

        private static void SetDrill(bool on)
        {
            var temper = LoadTemper();
            WavePlay play = on ? DrillAsset() : ShieldWallAsset();
            using var serialized = new SerializedObject(temper);
            var plays = serialized.FindProperty("plays");
            if (plays == null)
                throw new InvalidOperationException($"The Bastion temper '{BastionTemperPath}' has no plays list.");
            plays.arraySize = 1;
            plays.GetArrayElementAtIndex(0).objectReferenceValue = play;
            serialized.ApplyModifiedProperties();
        }

        private static TacticsSettings LoadTemper()
        {
            var temper = AssetDatabase.LoadAssetAtPath<TacticsSettings>(BastionTemperPath);
            if (!temper)
                throw new InvalidOperationException($"The Bastion temper '{BastionTemperPath}' is missing.");
            if (temper.plays == null)
                throw new InvalidOperationException($"The Bastion temper '{BastionTemperPath}' has no plays list.");
            return temper;
        }

        private static ShieldWall ShieldWallAsset()
        {
            var wall = AssetDatabase.LoadAssetAtPath<ShieldWall>(ShieldWallPath);
            if (!wall)
                throw new InvalidOperationException($"The shield wall '{ShieldWallPath}' is missing.");
            return wall;
        }

        private static FormationDrill DrillAsset()
        {
            var drill = AssetDatabase.LoadAssetAtPath<FormationDrill>(DrillPath);
            if (!drill)
                throw new InvalidOperationException($"The formation drill '{DrillPath}' is missing.");
            return drill;
        }
    }
}
