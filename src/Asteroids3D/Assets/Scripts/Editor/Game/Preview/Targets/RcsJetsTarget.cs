using System;
using System.Collections.Generic;
using System.Linq;
using Ships.Visuals;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class RcsJetsTarget : TuningTarget
    {
        private static readonly GUIContent LiveryLabel = new("Flame colour",
            "Which faction's flame colour the flown ship's jets wear. Own flame keeps the ship's authored colour. " +
            "Changing it restarts the replay.");
        private static readonly GUIContent CloseUpLabel = new("Close-up",
            "On, the camera frames the flown ship close up; off, it keeps the game's own zoom, so you judge the jets " +
            "at the size players see them. Changing it restarts the replay.");

        private Faction[] factions;

        public override string Name => "RCS jets";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.RcsJets };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => new ScriptableObject[] { Feel(game) };

        public override void DrawControls(PreviewHost host)
        {
            EditorGUILayout.HelpBox("The picked ship loops strafe right, strafe left, hard rolls, a turn each way " +
                                    "and reverse. Fixture picks the ship. Knobs apply to the next frame drawn.",
                MessageType.None);
            factions ??= AssetDatabase.FindAssets("t:Faction")
                .Select(guid => AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(faction => faction.name).ToArray();
            var picked = EditorGUILayout.Popup(LiveryLabel, Array.IndexOf(factions, host.rcsJetLivery) + 1,
                factions.Select(faction => new GUIContent(faction.name)).Prepend(new GUIContent("Own flame")).ToArray());
            var livery = picked == 0 ? null : factions[picked - 1];
            var closeUp = EditorGUILayout.Toggle(CloseUpLabel, host.rcsJetCloseUp);
            if (livery == host.rcsJetLivery && closeUp == host.rcsJetCloseUp) return;
            host.rcsJetLivery = livery;
            host.rcsJetCloseUp = closeUp;
            if (host.IsReady && host.Entry == PreviewEntry.RcsJets) host.RestartReplay();
        }

        // Read through serialization, so the rig grows no member for the preview.
        private static RcsJetFeel Feel(GameHost game)
        {
            var feels = game.hangarOffer.ships.Select(ship =>
            {
                using var thrusters = new SerializedObject(ship.GetComponentInChildren<ThrusterVisuals>(true));
                return (RcsJetFeel)thrusters.FindProperty("rcsFeel").objectReferenceValue;
            }).Distinct().ToArray();
            if (feels.Length != 1 || !feels[0])
                throw new InvalidOperationException("Every hangar ship's thrusters must reference one RCS jet feel profile.");
            return feels[0];
        }
    }
}
