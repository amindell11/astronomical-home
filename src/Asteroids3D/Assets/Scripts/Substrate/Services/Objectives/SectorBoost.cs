using System;

namespace Substrate.Services.Objectives
{
    /// <summary>
    /// A boost shown on the HUD, held by the module that granted it until Close(). A timed boost counts
    /// down to <see cref="EndsAt"/>; a held one waits without a clock until its owner calls Start().
    /// </summary>
    public sealed class SectorBoost
    {
        private readonly Action<SectorBoost> close;

        public string Label { get; }

        public bool Held { get; private set; }

        /// <summary>The <c>Time.time</c> the boost runs out at; infinite while held.</summary>
        public float EndsAt { get; private set; }

        /// <summary>The <c>Time.time</c> a held boost's countdown began; negative infinity for one shown already timed.</summary>
        public float StartedAt { get; private set; } = float.NegativeInfinity;

        internal SectorBoost(string label, float endsAt, bool held, Action<SectorBoost> close)
        {
            Label = label;
            EndsAt = endsAt;
            Held = held;
            this.close = close;
        }

        public void Start(float now, float endsAt)
        {
            if (!Held)
                throw new InvalidOperationException($"Boost '{Label}' is already counting down; only a held boost starts.");
            Held = false;
            StartedAt = now;
            EndsAt = endsAt;
        }

        public void Close() => close(this);
    }
}
