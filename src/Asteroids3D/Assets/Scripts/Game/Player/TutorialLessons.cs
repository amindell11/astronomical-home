using System;

namespace Game.Player
{
    /// <summary>
    /// Lessons of the guided opening, one bit each, remembered across runs.
    /// A hint bit is learned when that input is used; a line bit when the line is heard; choreography at the first dock.
    /// Values are pinned: a renumber would forget lessons already saved.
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
        ConeLine = 128,
        ClockLine = 256,
        WrongWayLine = 512,
        EarlyFightLine = 1024,
        AlarmLine = 2048,
        Choreography = 4096,
    }
}
