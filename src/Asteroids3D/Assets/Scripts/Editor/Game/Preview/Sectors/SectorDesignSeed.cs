using System.Globalization;
using System.Linq;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Preview.Sectors
{
    internal static class SectorDesignSeed
    {
        internal static int Get(Sector sector)
        {
            if (int.TryParse(SessionState.GetString(Key(sector), string.Empty), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var seed)) return seed;

            return sector.Spawners.OfType<AsteroidFieldSpawner>().First(spawner => spawner).PreviewSeed(sector);
        }

        internal static void Set(Sector sector, int seed)
        {
            SessionState.SetString(Key(sector), seed.ToString(CultureInfo.InvariantCulture));
            Repaint();
        }

        internal static void Reset(Sector sector)
        {
            SessionState.EraseString(Key(sector));
            Repaint();
        }

        private static void Repaint()
        {
            SceneView.RepaintAll();
            foreach (var window in Resources.FindObjectsOfTypeAll<SectorsWindow>()) window.Repaint();
        }

        private static string Key(Sector sector)
        {
            var stage = PrefabStageUtility.GetPrefabStage(sector.gameObject);
            var path = stage == null ? AssetDatabase.GetAssetPath(sector) : stage.assetPath;
            return "SectorsWindow.AsteroidLayoutSeed." + AssetDatabase.AssetPathToGUID(path);
        }
    }
}
