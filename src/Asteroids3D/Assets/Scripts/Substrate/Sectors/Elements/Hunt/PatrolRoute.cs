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
        /// The guided opening's first patrol waits <paramref name="wait"/> from where its first leg crosses the
        /// route to the lead station, <paramref name="crossingAhead"/> past the cover rock's level. It waits on the
        /// side away from the rock, swung <paramref name="swingDegrees"/> from square back toward the start, and the
        /// leg ends <paramref name="overshoot"/> beyond the crossing. Its loop comes back through the point
        /// <paramref name="approach"/> out on its waiting side.
        /// </summary>
        public static Vector2[] Opening(OpeningLayout opening, Vector2 center, float crossingAhead, float swingDegrees,
            float wait, float approach, float overshoot, out Vector2 spawn)
        {
            var along = Vector2.Dot(opening.Cover - opening.Start, opening.Heading) + crossingAhead;
            var crossing = opening.Start + opening.Heading * along;
            var swing = swingDegrees * Mathf.Deg2Rad;
            var back = -opening.CoverSide * Mathf.Cos(swing) - opening.Heading * Mathf.Sin(swing);
            spawn = crossing + back * wait;
            return new[] { crossing - back * overshoot, center, crossing + back * approach };
        }
    }
}
