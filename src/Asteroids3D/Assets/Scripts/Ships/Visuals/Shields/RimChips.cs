using UnityEngine;

namespace Ships.Visuals.Shields
{
    /// <summary>
    /// Which rim segments a shield still has: strength is read by counting them. Each value is the clock time the
    /// segment last changed, positive when it came back and negative when it was knocked off, which is all the
    /// shader needs to fly the chip in either direction. A hit takes its chips from the side it struck and throws
    /// them back along the shot, but never opens a hole longer than <see cref="LongestHole"/> while it can help it.
    /// </summary>
    public sealed class RimChips
    {
        public const float ClockStart = 100f;
        private const float LongAgo = 1f;
        private const int LongestHole = 3;
        private const float Ragged = 0.22f;
        private const float BlastDepth = 0.22f;
        public const float BreakWait = 0.05f;
        public const float BreakSweep = 0.2f;

        private readonly ShieldCut cut;
        private readonly bool[] covered;
        private readonly float[] rank;

        public float[] Segments { get; } = new float[ShieldCut.MaxSegments];

        /// <summary>Per segment: the direction its chip was last thrown, and how far in chip throws.</summary>
        public Vector4[] Throws { get; } = new Vector4[ShieldCut.MaxSegments];

        public RimChips(ShieldCut cut)
        {
            this.cut = cut;
            covered = new bool[cut.Rim.Length];
            rank = new float[cut.Rim.Length];
            // Golden-ratio steps scatter the order chips come back in.
            for (var i = 0; i < rank.Length; i++) rank[i] = Mathf.Repeat(i * 0.6180340f + 0.37f, 1f);
            Cover(-1f);
        }

        public bool Covers(int segment) => covered[segment];

        /// <summary>Limits the shield to the arc whose half-angle has this cosine; -1 is all the way round.</summary>
        public void Cover(float frontCosine)
        {
            for (var i = 0; i < covered.Length; i++)
            {
                var middle = cut.Middle(i);
                covered[i] = middle.y >= frontCosine * middle.magnitude - 1e-3f;
            }
        }

        public void Settle(float level)
        {
            for (var i = 0; i < Segments.Length; i++) Segments[i] = -LongAgo;
            Fill(level, LongAgo);
        }

        /// <summary>Moves the count to match the level. With no hit to blame, chips leave in scattered order.</summary>
        public void Track(float level, float clock, in ShieldHit? hit)
        {
            for (var excess = Held() - Wanted(level); excess > 0; excess--)
            {
                var chip = Loosest(hit);
                Segments[chip] = -clock;
                // Chips further round are thrown less far, keeping the spray on the struck side.
                Throws[chip] = hit.HasValue
                    ? Thrown(chip, hit.Value, 1.4f, hit.Value.Force * Mathf.Lerp(1f, 0.5f, cut.Round(chip, hit.Value.Entry.Arc)))
                    : (Vector4)cut.Outward(chip) + new Vector4(0f, 0f, 1f);
            }
            Fill(level, clock);
        }

        /// <summary>A break throws every segment, also the ones already lost, starting where the last hit landed.</summary>
        public void Shatter(float clock, in ShieldHit hit)
        {
            for (var i = 0; i < covered.Length; i++)
            {
                if (!covered[i]) continue;
                var far = Mathf.Clamp01((cut.Middle(i) - hit.Entry.Position).magnitude / (cut.Size * 1.2f));
                Segments[i] = -(clock + BreakWait + BreakSweep * far);
                Throws[i] = Thrown(i, hit, 0f, Mathf.Lerp(3.3f, 0.9f, far));
            }
        }

        // Chips fly from a point just inside the rim behind the hit; `back` leans them toward the shooter.
        private Vector4 Thrown(int segment, in ShieldHit hit, float back, float force)
        {
            var centre = hit.Entry.Position - hit.Back * (BlastDepth * cut.Size);
            var direction = ((cut.Middle(segment) - centre).normalized + hit.Back * back + cut.Outward(segment) * 0.3f).normalized;
            return new Vector4(direction.x, direction.y, force);
        }

        private void Fill(float level, float clock)
        {
            for (var missing = Wanted(level) - Held(); missing > 0; missing--)
            {
                var next = -1;
                for (var i = 0; i < covered.Length; i++)
                    if (covered[i] && Segments[i] < 0f && (next < 0 || rank[i] < rank[next])) next = i;
                Segments[next] = clock;
            }
        }

        private int Wanted(float level)
        {
            var all = 0;
            foreach (var yes in covered)
                if (yes) all++;
            if (level >= 0.9999f) return all;
            return level <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(level * all), 1, all - 1);
        }

        private int Held()
        {
            var held = 0;
            for (var i = 0; i < covered.Length; i++)
                if (covered[i] && Segments[i] > 0f) held++;
            return held;
        }

        private int Loosest(in ShieldHit? hit)
        {
            for (var hole = LongestHole; ; hole++)
            {
                var pick = -1;
                var best = float.PositiveInfinity;
                for (var i = 0; i < covered.Length; i++)
                {
                    if (!covered[i] || Segments[i] < 0f || HoleWithout(i) > hole) continue;
                    var hold = hit.HasValue ? cut.Round(i, hit.Value.Entry.Arc) + Ragged * (1f - rank[i]) : 1f - rank[i];
                    if (hold >= best) continue;
                    best = hold;
                    pick = i;
                }
                if (pick >= 0) return pick;
            }
        }

        private int HoleWithout(int segment)
        {
            var hole = 1;
            for (var i = Step(segment, 1); i != segment && Missing(i); i = Step(i, 1)) hole++;
            for (var i = Step(segment, -1); i != segment && Missing(i); i = Step(i, -1)) hole++;
            return hole;
        }

        private bool Missing(int segment) => covered[segment] && Segments[segment] < 0f;

        private int Step(int segment, int by) => (segment + by + covered.Length) % covered.Length;
    }
}
