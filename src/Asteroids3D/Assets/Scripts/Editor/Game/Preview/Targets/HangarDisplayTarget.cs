using System.Collections.Generic;
using UI.Hangar.Displays;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class HangarDisplayTarget : TuningTarget
    {
        public override string Name => "Hangar displays";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new ScriptableObject[] { Linked<HangarDisplayProfile>(game.hangarConsolePrefab, "displayProfile") };

        public override void DrawControls(PreviewHost host) =>
            EditorGUILayout.HelpBox("The run opens in the hangar; Restart Playtest returns to it.", MessageType.None);
    }
}
