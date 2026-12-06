using System;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Substrate.Sectors.Elements.Placement;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    public static class SpacedPoint
    {
        // Station spacing is best-effort; reserved locations are mandatory.
        public static Vector3 Around(Vector2 center, float minDistance, float maxDistance, int attempts,
            IReadOnlyList<Vector3> spacedFrom, float spacing, IReadOnlyList<ExclusionVolume> reservations = null)
        {
            Vector3? position = null;
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                var distance = UnityEngine.Random.Range(minDistance, maxDistance);
                if (!ClearPoint.TryOnRing(center, distance, angle, reservations, out var point)) continue;
                position = GamePlane.PlanePointToWorld(point);
                if (Spaced(position.Value, spacedFrom, spacing)) break;
            }
            return position ?? throw new InvalidOperationException($"No station point on the placement ring around {center} clears its reserved locations.");
        }

        private static bool Spaced(Vector3 point, IReadOnlyList<Vector3> others, float spacing)
        {
            foreach (var other in others)
                if ((point - other).sqrMagnitude < spacing * spacing) return false;
            return true;
        }
    }
}
