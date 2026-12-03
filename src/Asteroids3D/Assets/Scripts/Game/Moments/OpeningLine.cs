using System;
using System.Collections.Generic;

namespace Game.Moments
{
    public enum OpeningCue { Destination, WrongWay, Alarm }

    /// <summary>
    /// One companion line of the guided opening. The tutorial is the only raiser.
    /// StillDue drops a line whose beat has passed; Heard is how that line's lesson is learned.
    /// The sheet rows stay Draft until the owner signs the wording, so a slot can be raised
    /// before it has a line to speak.
    /// </summary>
    public sealed class OpeningLine : IHeardMoment
    {
        private readonly Func<bool> stillDue;
        private readonly Action heard;

        public OpeningLine(OpeningCue cue, Func<bool> stillDue, Action heard)
        {
            if (stillDue == null) throw new ArgumentNullException(nameof(stillDue));
            if (heard == null) throw new ArgumentNullException(nameof(heard));
            Slot = SlotFor(cue);
            this.stillDue = stillDue;
            this.heard = heard;
            Facts = new Dictionary<string, string>();
        }

        public string Slot { get; }
        public IReadOnlyDictionary<string, string> Facts { get; }
        public bool StillDue => stillDue();

        public void Heard(float readSeconds) => heard();

        public static string SlotFor(OpeningCue cue) => cue switch
        {
            OpeningCue.Destination => "opening.destination",
            OpeningCue.WrongWay => "opening.wrong-way",
            OpeningCue.Alarm => "opening.alarm",
            _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, $"No line slot for opening cue '{cue}'."),
        };
    }
}
