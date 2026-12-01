using System;
using System.Collections.Generic;
using System.Linq;
using AI.Navigation.Flight;
using AI.Plays;
using Diagnostics;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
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
            var gizmoOn = EditorGUILayout.Toggle("Wave play gizmo", GizmoView.IsOn(typeof(AI.AIFlight), "play"));
            if (EditorGUI.EndChangeCheck())
            {
                GizmoView.SetOn(typeof(AI.AIFlight), "play", gizmoOn);
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            var flightGizmoOn = EditorGUILayout.Toggle("Flight vectors gizmo",
                GizmoView.IsOn(typeof(AI.AIFlight), "flight"));
            if (EditorGUI.EndChangeCheck())
            {
                GizmoView.SetOn(typeof(AI.AIFlight), "flight", flightGizmoOn);
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            var selection = (FlightControllerOverride)EditorGUILayout.EnumPopup("Flight controller",
                FlightControllerPolicy.Selection);
            if (EditorGUI.EndChangeCheck())
                FlightControllerPolicy.Selection = selection;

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

            var run = director.LatestRun;
            if (run == null || run.Broken)
            {
                EditorGUILayout.LabelField("No wave play running.");
                return;
            }

            var mirror = (run.Mirror < 0 ? "" : "+") + run.Mirror;
            EditorGUILayout.LabelField($"{run.Play.name} · {run.Stage} · mirror {mirror} · minions {run.Flying}");
        }

        private static IEnumerable<ScriptableObject> Listed(GameHost game)
        {
            foreach (var row in game.sessionProfile.run.Sectors)
            {
                if (!row.faction) continue;
                foreach (var play in row.faction.Rival.plays)
                {
                    if (!play) continue;
                    yield return play;
                }

                yield return row.faction;
            }
        }

        private const string BastionPath = "Assets/Settings/Factions/Bastion.asset";
        private const string ShieldWallPath = "Assets/Settings/AI/Plays/ShieldWall.asset";
        private const string DrillPath = "Assets/Settings/AI/Plays/FormationDrill.asset";

        private static bool DrillOn()
        {
            var plays = LoadBastion().Rival.plays;
            return plays.Length == 1 && plays[0] as FormationDrill != null;
        }

        private static void SetDrill(bool on)
        {
            var bastion = LoadBastion();
            WavePlay play = on ? DrillAsset() : ShieldWallAsset();
            using var serialized = new SerializedObject(bastion);
            var plays = serialized.FindProperty("signature.plays");
            if (plays == null)
                throw new InvalidOperationException($"The Bastion faction '{BastionPath}' has no rival plays list.");
            plays.arraySize = 1;
            plays.GetArrayElementAtIndex(0).objectReferenceValue = play;
            serialized.ApplyModifiedProperties();
        }

        private static Faction LoadBastion()
        {
            var bastion = AssetDatabase.LoadAssetAtPath<Faction>(BastionPath);
            if (!bastion)
                throw new InvalidOperationException($"The Bastion faction '{BastionPath}' is missing.");
            return bastion;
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
