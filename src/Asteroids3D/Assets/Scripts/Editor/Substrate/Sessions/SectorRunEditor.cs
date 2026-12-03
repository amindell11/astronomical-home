using Game.Preview.Sectors;
using UnityEditor;
using UnityEngine;

namespace Substrate.Sessions
{
    [CustomEditor(typeof(SectorRun))]
    public sealed class SectorRunEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("Open in Sectors window"))
                SectorsWindow.Open();
            DrawDefaultInspector();
        }
    }
}
