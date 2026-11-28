using System.Collections.Generic;
using System.Linq;
using AI.Pilots;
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
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => Listed(game).Distinct();

        public override void DrawControls(PreviewHost host)
        {
            EditorGUILayout.HelpBox(
                "Fly a faction below, turn the gizmo on, and watch the Scene view beside the Game view. " +
                "[ and ] halve and double time, \\ restores it.",
                MessageType.None);
            var sectors = host.gameHostPrefab.sessionProfile.run.Sectors;
            var seen = new HashSet<Faction>();
            var fly = -1;
            EditorGUILayout.BeginHorizontal();
            for (var index = 0; index < sectors.Count; index++)
            {
                var row = sectors[index];
                if (!row.faction || !seen.Add(row.faction)) continue;
                if (GUILayout.Button("Fly " + ObjectNames.NicifyVariableName(row.faction.id)))
                    fly = index;
            }
            EditorGUILayout.EndHorizontal();
            // Restart leaves the rest of this draw on stale state.
            if (fly >= 0)
            {
                PreviewControlPanel.FlyCombat(fly);
                GUIUtility.ExitGUI();
            }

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
    }
}
