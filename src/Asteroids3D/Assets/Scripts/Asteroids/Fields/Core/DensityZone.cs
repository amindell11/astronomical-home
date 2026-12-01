using System;
using UnityEngine;

namespace Asteroids.Fields.Core
{
    public enum DensityZoneShape
    {
        Disk = 0,
        Capsule = 1,
    }

    /// <summary>
    /// Static authored region in field-relative plane space that multiplies local
    /// asteroid density with a smooth edge falloff. Disk uses Center and Radius;
    /// Capsule spans the segment from Center to End with the given Radius.
    /// </summary>
    [Serializable]
    public struct DensityZone
    {
        public DensityZoneShape Shape;
        public Vector2 Center;
        public Vector2 End;
        public float Radius;
        public float Falloff;
        public float Multiplier;

        public float Evaluate(Vector2 planePos)
        {
            var radius = Mathf.Max(0f, Radius);
            var dist = Shape == DensityZoneShape.Capsule
                ? DistanceToSegment(planePos, Center, End) - radius
                : Vector2.Distance(planePos, Center) - radius;

            float weight;
            if (dist <= 0f)
            {
                weight = 1f;
            }
            else if (Falloff <= 0f || dist >= Falloff)
            {
                return 1f;
            }
            else
            {
                var u = dist / Falloff;
                weight = 1f - u * u * (3f - 2f * u);
            }

            return Mathf.Lerp(1f, Mathf.Max(0f, Multiplier), weight);
        }

        public static float EvaluateCombined(DensityZone[] zones, Vector2 planePos)
        {
            if (zones == null || zones.Length == 0) return 1f;

            var minFactor = 1f;
            var maxFactor = 1f;
            for (var i = 0; i < zones.Length; i++)
            {
                var f = zones[i].Evaluate(planePos);
                if (f < minFactor) minFactor = f;
                if (f > maxFactor) maxFactor = f;
            }
            return minFactor * maxFactor;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var lenSq = ab.sqrMagnitude;
            if (lenSq <= 1e-8f) return Vector2.Distance(p, a);
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
