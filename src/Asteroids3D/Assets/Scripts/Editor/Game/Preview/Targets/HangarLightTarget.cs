using System.Collections.Generic;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class HangarLightTarget : TuningTarget
    {
        public override string Name => "Hangar light";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new ScriptableObject[] { Linked<HangarLightProfile>(game.hangarConsolePrefab, "lightProfile") };

        public override void DrawControls(PreviewHost host) =>
            EditorGUILayout.HelpBox("The run opens in the hangar; Restart Playtest returns to it.", MessageType.None);
    }
}
