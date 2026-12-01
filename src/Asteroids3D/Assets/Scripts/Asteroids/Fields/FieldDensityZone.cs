using Asteroids.Fields.Core;
using Substrate;
using UnityEngine;

namespace Asteroids.Fields
{
    /// <summary>
    /// Static authored region in a sector prefab that scales ambient asteroid density inside a disk or capsule.
    /// Wire onto <see cref="UpdatingAsteroidField"/> to sculpt approach channels, thinned courts, and dense flank
    /// belts while preserving deterministic chunk streaming and persistent asteroid destruction.
    /// </summary>
    public sealed class FieldDensityZone : MonoBehaviour
    {
        [Tooltip("Geometry of the density region in the play plane: Disk covers a circle around this transform; " +
                 "Capsule covers a corridor along this transform's local X axis.")]
        [SerializeField] private DensityZoneShape shape = DensityZoneShape.Disk;

        [Tooltip("Inner full-strength radius of the disk or capsule half-width, in units (min 0.5). " +
                 "Raise to widen the cleared lane or dense pocket; lower to tighten its core footprint.")]
        [SerializeField, Min(0.5f)] private float radius = 20f;

        [Tooltip("Center-to-center segment length of a Capsule zone along local X, in units (min 0; ignored for Disk). " +
                 "Raise to stretch a shipping channel or rubble belt; rotate the GameObject to aim it.")]
        [SerializeField, Min(0f)] private float capsuleLength = 60f;

        [Tooltip("Feathering band past the inner radius where density blends smoothly back to the 1.0 baseline, " +
                 "in units (0 = hard boundary, 12 to 36 u = organic transition). Raise for softer edges.")]
        [SerializeField, Min(0f)] private float falloff = 16f;

        [Tooltip("Local asteroid density multiplier at the zone's core (0 = empty channel, 0.1 to 0.5 = thinned " +
                 "space, 1.0 = unchanged baseline, 1.5 to 2.5 = dense rubble belt or shoal pocket).")]
        [SerializeField, Range(0f, 3f)] private float multiplier = 0.15f;

        public DensityZoneShape Shape => shape;
        public float Radius => radius;
        public float CapsuleLength => capsuleLength;
        public float Falloff => falloff;
        public float Multiplier => multiplier;

        public DensityZone ToAbsoluteDensityZone()
        {
            var center = GamePlane.WorldPointToPlane(transform.position);
            var scale = transform.lossyScale;
            var radialScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            if (radialScale <= 1e-4f) radialScale = 1f;

            var scaledRadius = Mathf.Max(0f, radius) * radialScale;
            var scaledFalloff = Mathf.Max(0f, falloff) * radialScale;

            if (shape != DensityZoneShape.Capsule || capsuleLength <= 1e-4f)
            {
                return new DensityZone
                {
                    Shape = DensityZoneShape.Disk,
                    Center = center,
                    End = center,
                    Radius = scaledRadius,
                    Falloff = scaledFalloff,
                    Multiplier = Mathf.Max(0f, multiplier),
                };
            }

            var axis = GamePlane.WorldDirToPlane(transform.right);
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector2.right;
            var halfLen = capsuleLength * 0.5f * Mathf.Abs(scale.x);
            return new DensityZone
            {
                Shape = DensityZoneShape.Capsule,
                Center = center - axis * halfLen,
                End = center + axis * halfLen,
                Radius = scaledRadius,
                Falloff = scaledFalloff,
                Multiplier = Mathf.Max(0f, multiplier),
            };
        }
    }
}
