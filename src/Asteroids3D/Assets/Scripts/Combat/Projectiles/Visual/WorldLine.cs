using Substrate;
using UnityEngine;
using UnityEngine.Rendering;

namespace Combat.Projectiles.Visual
{
    public static class WorldLine
    {
        /// <summary>A hidden, shadowless line under <paramref name="parent"/> whose points are world positions.</summary>
        public static LineRenderer Create(Transform parent, string name, Material material, int points, bool loop)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = points;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        public static void DrawCircle(this LineRenderer line, Vector3 centre, float radius)
        {
            var points = line.positionCount;
            for (var i = 0; i < points; i++)
            {
                var angle = 2f * Mathf.PI * i / points;
                line.SetPosition(i, centre + GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius));
            }
        }
    }
}
