using UnityEditor;
using UnityEditor.Overlays;

namespace Game.Preview.Sectors
{
    [Overlay(typeof(SceneView), "Sector Design", true)]
    internal sealed class SectorDesignOverlay : IMGUIOverlay, ITransientOverlay
    {
        public bool visible => SectorDesign.IsActive;

        public override void OnGUI() => SectorDesign.DrawControls();
    }
}
