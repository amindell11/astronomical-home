using System;
using UnityEngine;

namespace Game.Tutorial
{
    [Serializable]
    public sealed class TutorialFeel
    {
        [Tooltip("Seconds of quiet flight before Ellis's arrival line and the first movement chip. 0 starts immediately; raise it to let the player settle in after launch.")]
        [Min(0f)] public float arrivalQuietSeconds = 1.8f;

        [Tooltip("Planar distance in world units flown after learning thrust and aim before the strafe chip becomes due. 0 makes it due immediately; raise it to give the player more room to practise.")]
        [Min(0f)] public float strafeTravelDistance = 35f;

        [Tooltip("Maximum seconds after learning thrust and aim before the strafe chip becomes due, even without travel. 0 makes it immediate; raise it to allow more unprompted exploration.")]
        [Min(0f)] public float strafeDelaySeconds = 2.5f;

        [Tooltip("Seconds between finishing the kit check with Stealth and Ellis acknowledging the cloak. 0 acknowledges it immediately; raise it to leave more time for the quiet of the cloak.")]
        [Min(0f)] public float stealthAckDelaySeconds = 1.5f;

        [Tooltip("Seconds spent continuously inside the lead mod station's ring before Ellis reminds the player to dock. 0 reminds them immediately; raise it to give them longer to find the dock key.")]
        [Min(0f)] public float dockStuckSeconds = 4f;

        [Tooltip("Seconds after the hunt alarm before Ellis introduces the incoming enemies. 0 speaks immediately; raise it to leave more time to read the alarm banner.")]
        [Min(0f)] public float alarmLineDelaySeconds = 2f;

        [Tooltip("Extra distance beyond the gap to the lead mod station at its reveal, in world units, that counts as flying the wrong way. 0 allows any move away to trigger the line; raise it to allow more exploration.")]
        [Min(0f)] public float wrongWayMargin = 25f;
    }
}
