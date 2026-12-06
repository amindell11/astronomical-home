using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Factions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Waves
{
    internal static class WaveFormation
    {
        internal static Vector2[] Slots(Vector2 center, float bearing, int count, float radius, float spread)
        {
            var slots = new Vector2[count];
            var step = spread / radius;
            for (var i = 0; i < count; i++)
                slots[i] = Point(center, bearing + (i - (count - 1) / 2f) * step, radius);
            return slots;
        }

        internal static (Vector2[] points, int[] places) Place(Vector2 center, float bearing,
            IReadOnlyList<ArrivalRole> roles, float spawnRadius, float groupSpread, float backlineDepth, float flankSpread)
        {
            var points = new Vector2[roles.Count];
            var angles = new float[roles.Count];
            var indices = Enumerable.Range(0, roles.Count).ToArray();

            void Arc(ArrivalRole role, float radius)
            {
                var members = indices.Where(i => roles[i] == role).ToArray();
                var middle = (members.Length - 1) / 2;
                var slot = 0;
                foreach (var i in members)
                {
                    if (i != 0 && roles[0] == role && slot == middle) slot++;
                    var place = i == 0 ? middle : slot++;
                    angles[i] = bearing + (place - (members.Length - 1) / 2f) * (groupSpread / radius);
                    points[i] = Point(center, angles[i], radius);
                }
            }

            Arc(ArrivalRole.FrontScreen, spawnRadius);
            Arc(ArrivalRole.Backline, spawnRadius + backlineDepth);
            var edge = Mathf.Max(0, roles.Count(r => r == ArrivalRole.FrontScreen) - 1) * groupSpread / (2f * spawnRadius);
            var flank = 0;
            foreach (var i in indices.Where(i => roles[i] == ArrivalRole.Flank))
            {
                var sign = flank % 2 == 0 ? -1 : 1;
                angles[i] = bearing + sign * (edge + (flank / 2 + 1) * flankSpread / spawnRadius);
                points[i] = Point(center, angles[i], spawnRadius);
                flank++;
            }

            var places = new int[roles.Count];
            var minus = 0;
            var plus = 0;
            foreach (var i in indices.Skip(1).OrderBy(i => Mathf.Abs(angles[i] - angles[0])))
                places[i] = angles[i] < angles[0] ? --minus : ++plus;
            return (points, places);
        }

        private static Vector2 Point(Vector2 center, float angle, float radius) =>
            center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }
}
