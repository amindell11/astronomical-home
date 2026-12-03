using System;
using UnityEngine;

namespace Game.Tutorial
{
    [Serializable]
    public sealed class TutorialFeel
    {
        [Tooltip("Fraction of the starting distance to the lead mod station, from 0 to 1, the player must close " +
                 "before the strafe chip becomes due. 0.3 means about a third of the gap. Lower it to teach strafing " +
                 "sooner on the flight to the station; raise it to leave the first stretch to thrust and aim.")]
        [Range(0f, 1f)] public float strafeProgress = .3f;

        [Tooltip("Extra distance past the starting gap to the lead mod station, in world units, that counts as flying " +
                 "the wrong way. The companion mentions it once. About 25 is a clear turn away; raise it if a small " +
                 "drift should stay quiet.")]
        [Min(0f)] public float wrongWayMargin = 25f;
    }
}
