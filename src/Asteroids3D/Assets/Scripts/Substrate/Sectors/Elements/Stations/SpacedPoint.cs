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
            IReadOnlyList<Vector3> spacedFrom, float spacing, IReadOnlyList<ExclusionVolume> reservations = null) =>
            ClearPoint.Around(center, minDistance, maxDistance, attempts, reservations,
                point => Spaced(GamePlane.PlanePointToWorld(point), spacedFrom, spacing));

        private static bool Spaced(Vector3 point, IReadOnlyList<Vector3> others, float spacing)
        {
            foreach (var other in others)
                if ((point - other).sqrMagnitude < spacing * spacing) return false;
            return true;
        }
    }
}
