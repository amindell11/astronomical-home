using System;

namespace Game.Player
{
    /// <summary>
    /// Lessons remembered across runs, one bit each: the guided opening, plus reload in every sector.
    /// A hint bit is learned when that input is used; a line bit when the line is heard.
    /// Values are pinned: a renumber would forget lessons already saved, and retired bits leave gaps.
    /// </summary>
    [Flags]
    public enum TutorialLessons
    {
        None = 0,
        ThrustHint = 1,
        AimHint = 2,
        StrafeHint = 4,
        KeystoneHint = 8,
        PrimaryHint = 16,
        SecondaryHint = 32,
        DestinationLine = 64,
        WrongWayLine = 512,
        AlarmLine = 2048,
        ReloadHint = 4096,
    }
}
