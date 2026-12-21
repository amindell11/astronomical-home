using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal readonly struct BeamTarget
    {
        public BeamTarget(float distance, float hull, float shield, bool rock)
        {
            Distance = distance;
            Hull = hull;
            Shield = shield;
            Rock = rock;
        }

        public float Distance { get; }
        public float Hull { get; }
        public float Shield { get; }
        public bool Rock { get; }
    }

    internal readonly struct BeamHit
    {
        public BeamHit(float distance, bool rock, bool killed, float passedOn)
        {
            Distance = distance;
            Rock = rock;
            Killed = killed;
            PassedOn = passedOn;
        }

        public float Distance { get; }
        public bool Rock { get; }
        public bool Killed { get; }
        public float PassedOn { get; }
    }

    /// <summary>
    /// One railgun shot against staged targets, nearest first. A shield soaks, the hull takes what
    /// remains, and a kill passes its overkill on. A survivor, or a kill that spends the beam, stops it.
    /// </summary>
    internal sealed class BeamStrike
    {
        private BeamStrike(float range) => End = range;

        public List<BeamHit> Hits { get; } = new();
        public float End { get; private set; }

        public static BeamStrike Fire(float damage, float range, IReadOnlyList<BeamTarget> targets)
        {
            var strike = new BeamStrike(range);
            var remaining = damage;
            foreach (var target in targets.Where(target => target.Distance <= range).OrderBy(target => target.Distance))
            {
                var shield = Mathf.Min(target.Shield, remaining);
                var hull = Mathf.Min(target.Hull, remaining - shield);
                var killed = hull >= target.Hull;
                remaining = killed ? remaining - shield - hull : 0f;
                strike.Hits.Add(new BeamHit(target.Distance, target.Rock, killed, remaining));
                if (remaining > 0f) continue;
                strike.End = target.Distance;
                break;
            }
            return strike;
        }
    }
}
