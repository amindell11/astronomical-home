using System;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields.Core;
using UnityEngine;

namespace Substrate.Sectors.Elements.Placement
{
    public static class ClearPoint
    {
        public static bool IsClear(IObstacleField field, Vector2 planePoint, float clearance) =>
            field == null || !field.AnyObstacleWithin(planePoint, clearance);

        /// <summary>
        /// A random plane point between the two distances from <paramref name="center"/> with no asteroid within
        /// <paramref name="clearance"/>. Reservations are mandatory; asteroid clearance is best-effort.
        /// </summary>
        public static Vector3 Around(Vector2 center, float minDistance, float maxDistance, float clearance,
            IObstacleField field, int attempts, IReadOnlyList<ExclusionVolume> reservations = null) =>
            Around(center, minDistance, maxDistance, attempts, reservations, point => IsClear(field, point, clearance));

        /// <summary>The first unreserved ring point that is <paramref name="wanted"/>, else the last unreserved one.</summary>
        internal static Vector3 Around(Vector2 center, float minDistance, float maxDistance, int attempts,
            IReadOnlyList<ExclusionVolume> reservations, Predicate<Vector2> wanted)
        {
            Vector3? position = null;
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                var distance = UnityEngine.Random.Range(minDistance, maxDistance);
                if (!TryOnRing(center, distance, angle, reservations, out var planePoint)) continue;
                position = GamePlane.PlanePointToWorld(planePoint);
                if (wanted(planePoint)) break;
            }
            return position ?? throw new InvalidOperationException($"No point on the placement ring around {center} clears its reserved locations.");
        }

        internal static bool Outside(Vector2 point, ExclusionVolume reservation) =>
            (point - reservation.Center).sqrMagnitude >= reservation.Radius * reservation.Radius;

        internal static bool TryOnRing(Vector2 center, float distance, float angle,
            IReadOnlyList<ExclusionVolume> reservations, out Vector2 point)
        {
            const float turn = 2f * Mathf.PI;
            Vector2 At(float bearing) => center + new Vector2(Mathf.Cos(bearing), Mathf.Sin(bearing)) * distance;
            bool Available(Vector2 candidate)
            {
                if (reservations == null) return true;
                foreach (var reservation in reservations)
                    if (!Outside(candidate, reservation)) return false;
                return true;
            }

            point = At(angle);
            if (Available(point)) return true;
            if (distance == 0f) return false;

            // Circle intersections partition the ring into arcs of constant availability.
            var boundaries = new List<float> { 0f, turn };
            foreach (var reservation in reservations)
            {
                var delta = reservation.Center - center;
                var length = delta.magnitude;
                if (length == 0f) continue;
                var cosine = (length * length + distance * distance - reservation.Radius * reservation.Radius)
                             / (2f * length * distance);
                if (cosine <= -1f || cosine >= 1f) continue;
                var bearing = Mathf.Atan2(delta.y, delta.x);
                var halfArc = Mathf.Acos(cosine);
                boundaries.Add(Mathf.Repeat(bearing - halfArc, turn));
                boundaries.Add(Mathf.Repeat(bearing + halfArc, turn));
            }
            boundaries.Sort();

            var arcs = new List<Vector2>();
            for (var i = 1; i < boundaries.Count; i++)
            {
                if (boundaries[i] <= boundaries[i - 1]) continue;
                var midpoint = At((boundaries[i - 1] + boundaries[i]) * .5f);
                if (Available(midpoint)) arcs.Add(midpoint);
            }
            if (arcs.Count == 0) return false;
            point = arcs[UnityEngine.Random.Range(0, arcs.Count)];
            return true;
        }
    }
}
