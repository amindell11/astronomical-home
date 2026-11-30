using System;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>
    /// Marks an authored terrain prop (such as a Half Slab or Caltrops cluster) as solid cover and collision
    /// geometry. At sector setup, <see cref="FixedTerrain"/> builds a static play-plane box collider on a child
    /// under this root (so visual float on the model child never moves the collider), covers its footprint with
    /// obstacle circles for AI navigation, and carves a clearing so ambient asteroids stay out of it.
    /// </summary>
    public sealed class SolidTerrainProp : MonoBehaviour
    {
        private const float ColliderThickness = 6f;

        [Tooltip("Width and depth of the solid footprint in this prop's local XY play plane, in units. " +
                 "Raise to make the cover collider wider; lower to tighten collisions around the visual mesh.")]
        [SerializeField] private Vector2 planeSize = new(8f, 3f);

        [Tooltip("Offset of the solid footprint centre in this prop's local XY play plane, in units, for props " +
                 "whose mesh pivot sits off-centre.")]
        [SerializeField] private Vector2 planeOffset = Vector2.zero;

        [Tooltip("Extra clearance radius, in units, added past the prop's half-diagonal so ambient field asteroids " +
                 "do not spawn overlapping it. 0 carves only the footprint itself.")]
        [SerializeField, Min(0f)] private float clearMargin = 4f;

        [Tooltip("Number of obstacle circles placed along the longer play-plane axis for AI pathing (1 to 12). " +
                 "More circles hug long narrow slabs tighter at the cost of extra obstacle rows.")]
        [SerializeField, Range(1, 12)] private int coverCircles = 3;

        [Tooltip("Put the collider on the Asteroid layer so patrol sight cones, enemy sight, missile locks, lasers " +
                 "and pellets stop on this prop. Turn off for physical bump hazards that stay transparent to sight.")]
        [SerializeField] private bool blocksSight = true;

        [Tooltip("Apply the sector asteroid field's collision damage law when a ship hits this prop. Turn off for " +
                 "non-damaging cover bumpers.")]
        [SerializeField] private bool dealsContactDamage = true;

        private GameObject colliderHost;

        public void Build(UpdatingAsteroidField field, List<DetectedObstacle> obstacles, List<ExclusionVolume> clearings)
        {
            Clear();
            var width = Mathf.Max(0.5f, planeSize.x);
            var height = Mathf.Max(0.5f, planeSize.y);

            colliderHost = new GameObject("CoverCollider");
            colliderHost.transform.SetParent(transform, false);
            if (blocksSight) colliderHost.layer = LayerIds.Asteroid;

            var box = colliderHost.AddComponent<BoxCollider>();
            box.center = new Vector3(planeOffset.x, planeOffset.y, 0f);
            box.size = new Vector3(width, height, ColliderThickness);

            if (dealsContactDamage && field)
                colliderHost.AddComponent<GiantRockContact>().Initialize(field);

            var scale = transform.lossyScale;
            var halfX = width * 0.5f * Mathf.Abs(scale.x);
            var halfY = height * 0.5f * Mathf.Abs(scale.y);
            var worldCentre = transform.TransformPoint(new Vector3(planeOffset.x, planeOffset.y, 0f));
            var planeCentre = GamePlane.WorldPointToPlane(worldCentre);

            var xMajor = halfX >= halfY;
            var major = xMajor ? halfX : halfY;
            var minor = xMajor ? halfY : halfX;
            var axis = GamePlane.WorldDirToPlane(xMajor ? transform.right : transform.up);
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector2.right;

            var count = Mathf.Max(1, coverCircles);
            var step = (2f * major) / count;
            var radius = Mathf.Sqrt((step * 0.5f) * (step * 0.5f) + minor * minor);
            for (var i = 0; i < count; i++)
            {
                var along = -major + (i + 0.5f) * step;
                var point = planeCentre + axis * along;
                obstacles.Add(new DetectedObstacle(GamePlane.PlanePointToWorld(point), radius, box));
            }

            var reach = Mathf.Sqrt(halfX * halfX + halfY * halfY) + clearMargin;
            clearings.Add(new ExclusionVolume { Center = planeCentre, Radius = reach });
        }

        public void Clear()
        {
            if (!colliderHost) return;
            if (Application.isPlaying) Destroy(colliderHost);
            else DestroyImmediate(colliderHost);
            colliderHost = null;
        }
    }
}
