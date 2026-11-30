using UnityEngine;

namespace Substrate.Sectors.Elements.Stations.Visual
{
    /// <summary>A smooth wander in -1..1 per axis, for placed visuals that drift about a rest pose.</summary>
    internal static class PlacedWander
    {
        public static Vector3 At(float t, float lane) => new(
            Mathf.PerlinNoise(t, lane) * 2f - 1f,
            Mathf.PerlinNoise(t, lane + 17f) * 2f - 1f,
            Mathf.PerlinNoise(t, lane + 31f) * 2f - 1f);
    }
}
