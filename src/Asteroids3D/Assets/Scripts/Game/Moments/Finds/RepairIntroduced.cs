using System;

namespace Game.Moments.Finds
{
    public sealed class RepairIntroduced : SectorMoment, IHeardMoment
    {
        private readonly Func<bool> stillDue;
        private readonly Action heard;

        public const string IntroSlot = "repair-intro";

        public bool StillDue => stillDue();

        /// <param name="sector">1-based.</param>
        /// <param name="stillDue">The repair objective still shows.</param>
        /// <param name="heard">Records that the save has heard the introduction.</param>
        public RepairIntroduced(int sector, Func<bool> stillDue, Action heard) : base(IntroSlot, sector)
        {
            this.stillDue = stillDue ?? throw new ArgumentNullException(nameof(stillDue));
            this.heard = heard ?? throw new ArgumentNullException(nameof(heard));
        }

        public void Heard(float readSeconds) => heard();
    }
}
