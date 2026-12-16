using System.Linq;
using System.Text;
using Asteroids.Spawning;
using UnityEditor;
using UnityEngine;

namespace Asteroids
{
    /// <summary>
    /// Rebakes the covering-sphere lobes of every AsteroidSpawnSettings asset and saves them. Nothing
    /// bakes lobes on import; <see cref="AsteroidGeometryBuildGate"/> refuses a build with stale ones.
    /// </summary>
    public static class AsteroidLobeRebaker
    {
        [MenuItem("Tools/Asteroids/Rebake Asteroid Lobes")]
        public static void RebakeAll()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Asteroid lobe rebake ===");

            foreach (var guid in AssetDatabase.FindAssets("t:AsteroidSpawnSettings"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(path);
                sb.AppendLine($"-- {path}");
                for (int i = 0; i < settings.meshInfos.Length; i++)
                {
                    var info = settings.meshInfos[i];
                    if (!info.mesh) { sb.AppendLine("   (null mesh)"); continue; }

                    info.cachedLobes = AsteroidLobeBaker.Bake(info.mesh, out float aspect);
                    info.cachedLobeAspect = aspect;
                    settings.meshInfos[i] = info;

                    var lobes = info.cachedLobes.Select(lobe =>
                        $"(({lobe.center.x:F3},{lobe.center.y:F3},{lobe.center.z:F3}), r={lobe.radius:F3})");
                    sb.AppendLine($"   {info.mesh.name}: aspect={aspect:F3} K={info.cachedLobes.Length} " +
                                  $"lobes=[{string.Join(", ", lobes)}]");
                }
                EditorUtility.SetDirty(settings);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(sb.ToString());
        }
    }
}
