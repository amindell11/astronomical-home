using System;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Damage;
using Substrate;
using UnityEngine;

namespace Asteroids
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FixedCover : MonoBehaviour, IDamageable
    {
        private CollisionDamageLaw? law;
        private Collider[] solidColliders;

        internal Collider[] SolidColliders => solidColliders;

        /// <summary>One outline per solid collider, fixed at registration; the cover never moves.</summary>
        internal ExclusionFootprint[] Footprint { get; private set; }

        private void Awake()
        {
            var body = GetComponent<Rigidbody>();
            if (!body.isKinematic)
                throw new InvalidOperationException($"{name}: fixed cover requires a kinematic Rigidbody.");
            solidColliders = GetComponentsInChildren<Collider>(true);
            foreach (var collider in solidColliders)
                if (collider.isTrigger || collider.gameObject.layer != LayerIds.Asteroid || collider.attachedRigidbody != body)
                    throw new InvalidOperationException($"{collider.name}: fixed cover needs solid asteroid-layer colliders on its compound body.");
            Footprint = Array.ConvertAll(solidColliders, PlaneFootprint);
            DamageableColliders.Register(this, solidColliders);
        }

        private static ExclusionFootprint PlaneFootprint(Collider solid)
        {
            var t = solid.transform;
            var box = solid as BoxCollider;
            if (box)
            {
                var corners = new List<Vector2>(8);
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);
                    corners.Add(GamePlane.WorldPointToPlane(t.TransformPoint(box.center + Vector3.Scale(box.size, corner))));
                }
                return new ExclusionFootprint(new[] { ExclusionFootprint.ConvexHull(corners) });
            }
            var mesh = solid as MeshCollider;
            if (!mesh) throw new InvalidOperationException($"{solid.name}: fixed cover supports box and mesh colliders only.");
            var points = Project(t, mesh.sharedMesh.vertices);
            if (mesh.convex) return new ExclusionFootprint(new[] { ExclusionFootprint.ConvexHull(points) });

            var triangles = mesh.sharedMesh.triangles;
            var polygons = new List<Vector2[]>(triangles.Length / 3);
            for (var i = 0; i < triangles.Length; i += 3)
            {
                Vector2 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                // Side walls project to slivers; the caps tile the solid.
                if (Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) > 1e-6f)
                    polygons.Add(new[] { a, b, c });
            }
            return new ExclusionFootprint(polygons.ToArray());
        }

#if UNITY_EDITOR
        internal ExclusionFootprint[] PreviewFootprints() =>
            Array.ConvertAll(GetComponentsInChildren<Collider>(true), PlaneFootprint);
#endif

        private static List<Vector2> Project(Transform t, Vector3[] vertices)
        {
            var points = new List<Vector2>(vertices.Length);
            foreach (var vertex in vertices) points.Add(GamePlane.WorldPointToPlane(t.TransformPoint(vertex)));
            return points;
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        internal void Initialize(CollisionDamageLaw collisionLaw) => law = collisionLaw;

        public float TakeDamage(in DamageInfo hit) => 0f;

        private void OnCollisionEnter(Collision collision)
        {
            if (!CollisionDamageLaw.TryShipContact(collision, out var struck, out var deltaV)) return;
            var collisionLaw = law ?? throw new InvalidOperationException($"{name}: fixed cover has no collision law.");
            var damage = collisionLaw.DamageTo(struck, deltaV);
            if (damage <= 0f) return;
            struck.TakeDamage(CollisionDamageLaw.Hit(struck, damage, DamageKind.FixedCoverCollision,
                0f, Vector3.zero, collision.GetContact(0).point));
        }
    }
}
