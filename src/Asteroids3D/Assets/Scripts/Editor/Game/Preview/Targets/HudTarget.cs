using System.Collections.Generic;
using UI.Projection;
using UI.Weapons;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class HudTarget : TuningTarget
    {
        public override string Name => "HUD";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[]
        {
            PreviewEntry.Startup, PreviewEntry.LowHull, PreviewEntry.Damage, PreviewEntry.Extraction, PreviewEntry.Combat
        };
        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => new ScriptableObject[] { CanopyProfile(game), ReadyFlash(game) };

        public override void DrawControls(PreviewHost host)
        {
            if (GUILayout.Button("Import tuner settings…")) CanopyTunerImportWindow.Open(CanopyProfile(host.gameHostPrefab));
        }

        internal static CanopyProjectionProfile CanopyProfile(GameHost game) =>
            Linked<CanopyProjection>(game.playerRig, "uiCamPrefab").Profile;

        private static ReadyFlashProfile ReadyFlash(GameHost game)
        {
            var overlay = Linked<Object>(game.playerRig, "overlayPrefab");
            return Linked<ReadyFlashProfile>(Linked<Object>(overlay, "weaponResources"), "readyFlash");
        }
    }
}
