using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Moments
{
    public enum OpeningCue
    {
        Arrival, Kit, KitDoneDash, KitDoneBlink, KitDoneOverdrive, KitDoneStealth, KitDoneRam,
        Destination, WrongWay, Dock, Alarm, Aim, Strafe, Secondary, Keystone,
    }

    /// <summary>
    /// One companion line of the guided opening. The tutorial is the only raiser.
    /// StillDue drops a line whose beat has passed; Heard can advance the tutorial.
    /// </summary>
    public sealed class OpeningLine : IHeardMoment
    {
        private readonly Func<bool> stillDue;
        private readonly Action heard;

        public OpeningLine(OpeningCue cue, Func<bool> stillDue, Action heard, Sprite icon = null, Color iconColor = default)
        {
            if (stillDue == null) throw new ArgumentNullException(nameof(stillDue));
            if (heard == null) throw new ArgumentNullException(nameof(heard));
            Slot = SlotFor(cue);
            Icon = icon;
            IconColor = iconColor;
            this.stillDue = stillDue;
            this.heard = heard;
            Facts = new Dictionary<string, string>();
        }

        public string Slot { get; }
        public Sprite Icon { get; }
        public Color IconColor { get; }
        public IReadOnlyDictionary<string, string> Facts { get; }
        public bool StillDue => stillDue();

        public void Heard(float readSeconds) => heard();

        public static string SlotFor(OpeningCue cue) => cue switch
        {
            OpeningCue.Arrival => "opening.arrival",
            OpeningCue.Aim => "opening.aim",
            OpeningCue.Strafe => "opening.strafe",
            OpeningCue.Kit => "opening.kit",
            OpeningCue.Secondary => "opening.secondary",
            OpeningCue.Keystone => "opening.keystone",
            OpeningCue.KitDoneDash => "opening.kit-done.dash",
            OpeningCue.KitDoneBlink => "opening.kit-done.blink",
            OpeningCue.KitDoneOverdrive => "opening.kit-done.overdrive",
            OpeningCue.KitDoneStealth => "opening.kit-done.stealth",
            OpeningCue.KitDoneRam => "opening.kit-done.ram",
            OpeningCue.Dock => "opening.dock",
            OpeningCue.Destination => "opening.destination",
            OpeningCue.WrongWay => "opening.wrong-way",
            OpeningCue.Alarm => "opening.alarm",
            _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, $"No line slot for opening cue '{cue}'."),
        };
    }
}
