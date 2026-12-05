using System;
using System.Collections.Generic;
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
        public BeamHit(float distance, bool rock, float arrived, float shieldTaken, float hullTaken, bool killed,
            float passedOn)
        {
            Distance = distance;
            Rock = rock;
            Arrived = arrived;
            ShieldTaken = shieldTaken;
            HullTaken = hullTaken;
            Killed = killed;
            PassedOn = passedOn;
        }

        public float Distance { get; }
        public bool Rock { get; }
        public float Arrived { get; }
        public float ShieldTaken { get; }
        public float HullTaken { get; }
        public bool Killed { get; }
        public float PassedOn { get; }
    }

    internal sealed class BeamResult
    {
        public BeamResult(BeamHit[] hits, float end, float unspent)
        {
            Hits = hits;
            End = end;
            Unspent = unspent;
        }

        public IReadOnlyList<BeamHit> Hits { get; }
        public float End { get; }
        public float Unspent { get; }
    }

    /// <summary>
    /// One railgun shot against staged targets, nearest first. A shield soaks, the hull takes what
    /// remains, and a kill passes its overkill on. A survivor, or a kill that spends the beam, stops it.
    /// </summary>
    internal static class BeamStrike
    {
        public static BeamResult Fire(float damage, float range, IReadOnlyList<BeamTarget> targets)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            var ordered = new List<BeamTarget>(targets.Count);
            for (var i = 0; i < targets.Count; i++)
                if (targets[i].Distance <= range) ordered.Add(targets[i]);
            ordered.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            var remaining = damage;
            var end = range;
            var hits = new List<BeamHit>(ordered.Count);
            for (var i = 0; i < ordered.Count; i++)
            {
                var target = ordered[i];
                var shield = Mathf.Min(target.Shield, remaining);
                var hull = Mathf.Min(target.Hull, remaining - shield);
                var killed = hull >= target.Hull;
                remaining = killed ? remaining - shield - hull : 0f;
                hits.Add(new BeamHit(target.Distance, target.Rock, shield + hull + remaining, shield, hull, killed,
                    remaining));
                if (remaining > 0f) continue;
                end = target.Distance;
                break;
            }

            return new BeamResult(hits.ToArray(), end, remaining);
        }
    }
}
