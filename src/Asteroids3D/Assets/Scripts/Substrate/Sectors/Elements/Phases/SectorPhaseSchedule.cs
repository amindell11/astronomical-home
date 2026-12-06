using System;

namespace Substrate.Sectors.Elements.Phases
{
    /// <summary>
    /// Where a sector phase table stands at an elapsed time: phases run in order after an opening
    /// lull, and a lull follows each phase's end. A closing lull, when the sector has one, follows the
    /// last phase, and then the table is done and its last row stays in force. The director can retime
    /// the current phase, end it early or hold it open, without moving any earlier boundary.
    /// </summary>
    public sealed class SectorPhaseSchedule
    {
        private readonly float[] phaseSeconds;
        private readonly float[] followingLulls;
        private readonly float openingLullSeconds;

        public SectorPhaseSchedule(SectorPhase[] phases, float lullSeconds, float openingLullSeconds,
            float closingLullSeconds)
        {
            if (phases == null || phases.Length == 0)
                throw new ArgumentException("A sector phase table needs at least one phase.", nameof(phases));
            phaseSeconds = new float[phases.Length];
            followingLulls = new float[phases.Length];
            this.openingLullSeconds = openingLullSeconds;
            for (var i = 0; i < phases.Length; i++)
            {
                phaseSeconds[i] = phases[i].seconds;
                followingLulls[i] = i == phases.Length - 1 ? closingLullSeconds : lullSeconds;
            }
        }

        public int Count => phaseSeconds.Length;
        internal bool HasClosingLull => followingLulls[Count - 1] > 0f;

        internal float PhaseEnd(int index) => PhaseStart(index) + phaseSeconds[index];

        internal bool Held(int index) => float.IsPositiveInfinity(phaseSeconds[index]);

        internal void ShiftPhaseEnd(int index, float seconds) => phaseSeconds[index] += seconds;

        internal void EndPhase(int index, float elapsed) =>
            phaseSeconds[index] = Math.Max(0f, elapsed - PhaseStart(index));

        internal void HoldPhase(int index) => phaseSeconds[index] = float.PositiveInfinity;

        private float PhaseStart(int index)
        {
            var start = openingLullSeconds;
            for (var i = 0; i < index; i++)
                start += phaseSeconds[i] + followingLulls[i];
            return start;
        }

        public SectorPhaseMark At(float elapsed)
        {
            var start = 0f;
            for (var i = 0; i < Count; i++)
            {
                var lullEnd = start + (i == 0 ? openingLullSeconds : followingLulls[i - 1]);
                if (elapsed < lullEnd) return new SectorPhaseMark(i, true, false, false, lullEnd - elapsed,
                    lullEnd - elapsed, elapsed - start);
                start = lullEnd;

                var end = start + phaseSeconds[i];
                var following = followingLulls[i];
                if (elapsed < end) return new SectorPhaseMark(i, false, false, false, end - elapsed,
                    end - elapsed + following, elapsed - start);
                start = end;
            }

            var closingLullSeconds = followingLulls[Count - 1];
            if (closingLullSeconds > 0f && elapsed < start + closingLullSeconds)
            {
                var left = start + closingLullSeconds - elapsed;
                return new SectorPhaseMark(Count - 1, true, true, false, left, left, elapsed - start);
            }

            return new SectorPhaseMark(Count - 1, false, false, true, 0f, 0f,
                elapsed - start - closingLullSeconds);
        }
    }

    public readonly struct SectorPhaseMark
    {
        // A lull's Index names the upcoming phase. A closing lull names the last.
        public int Index { get; }
        public bool InLull { get; }
        public bool Closing { get; }
        public bool Done { get; }
        public float SecondsLeft { get; }
        public float CountdownSeconds { get; }
        // Seconds into this sector phase or lull; once done, since the table finished.
        public float ElapsedSeconds { get; }

        public bool InOpeningLull => InLull && Index == 0 && !Closing;

        public SectorPhaseMark(int index, bool inLull, bool closing, bool done, float secondsLeft,
            float countdownSeconds, float elapsedSeconds)
        {
            Index = index;
            InLull = inLull;
            Closing = closing;
            Done = done;
            SecondsLeft = secondsLeft;
            CountdownSeconds = countdownSeconds;
            ElapsedSeconds = elapsedSeconds;
        }
    }
}
