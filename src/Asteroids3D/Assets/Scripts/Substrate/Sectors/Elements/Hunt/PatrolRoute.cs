using Substrate.Sectors.Elements.Placement;
using UnityEngine;

namespace Substrate.Sectors.Elements.Hunt
{
    internal static class PatrolRoute
    {
        public static Vector2[] Waypoints(Vector2 start, Vector2 center, Vector2 spawn, float startPass)
        {
            var approach = (start - spawn).normalized;
            // Square to the approach, so patrols on different bearings pass on different sides.
            var beside = new Vector2(-approach.y, approach.x);
            return new[] { start + beside * startPass, center, spawn };
        }

        /// <summary>
        /// The guided opening's first patrol waits <paramref name="approach"/> beside the route to the lead station,
        /// on the side away from the cover rock, and its first leg crosses that route square on,
        /// <paramref name="crossingAhead"/> past the rock's level, ending <paramref name="overshoot"/> beyond it.
        /// </summary>
        public static Vector2[] Opening(OpeningLayout opening, Vector2 center, float crossingAhead, float approach,
            float overshoot, out Vector2 spawn)
        {
            var along = Vector2.Dot(opening.Cover - opening.Start, opening.Heading) + crossingAhead;
            var crossing = opening.Start + opening.Heading * along;
            spawn = crossing - opening.CoverSide * approach;
            return new[] { crossing + opening.CoverSide * overshoot, center, spawn };
        }
    }
}
