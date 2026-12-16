using System;
using UnityEditor;
using UnityEngine;

namespace Utils
{
    internal static class PrefabEdit
    {
        /// <summary>Edits a prefab asset's contents and saves it. A throwing edit leaves the asset as it was.</summary>
        public static void Apply(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
