using System;
using UnityEngine;

namespace Game.Tutorial
{
    [Serializable]
    public sealed class TutorialFeel
    {
        [Tooltip("Fraction of the starting distance to the lead mod station, from 0 to 1, that counts as the flyby. " +
                 "Reaching it releases the patrols onto their routes with sight still off, and the strafe chip becomes due. " +
                 "0.3 means the player has closed about a third of the gap. Lower it to release the patrols sooner.")]
        [Range(0f, 1f)] public float flybyProgress = .3f;

        [Tooltip("Extra distance past the starting gap to the lead mod station, in world units, that counts as flying " +
                 "the wrong way. The companion mentions it once. About 25 is a clear turn away; raise it if a small " +
                 "drift should stay quiet.")]
        [Min(0f)] public float wrongWayMargin = 25f;
    }
}
