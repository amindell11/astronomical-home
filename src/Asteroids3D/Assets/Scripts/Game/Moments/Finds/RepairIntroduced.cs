using System;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Moments.Finds
{
    public sealed class RepairIntroduced : IHeardMoment
    {
        private readonly Func<bool> stillDue;
        private readonly Action heard;

        public const string IntroSlot = "repair-intro";

        public string Slot => IntroSlot;
        public IReadOnlyDictionary<string, string> Facts { get; }
        public bool StillDue => stillDue();

        /// <param name="sector">1-based.</param>
        /// <param name="stillDue">The repair objective still shows.</param>
        /// <param name="heard">Records that the save has heard the introduction.</param>
        public RepairIntroduced(int sector, Func<bool> stillDue, Action heard)
        {
            this.stillDue = stillDue ?? throw new ArgumentNullException(nameof(stillDue));
            this.heard = heard ?? throw new ArgumentNullException(nameof(heard));
            Facts = new Dictionary<string, string>
            {
                ["sector"] = sector.ToString(CultureInfo.InvariantCulture),
            };
        }

        public void Heard(float readSeconds) => heard();
    }
}
