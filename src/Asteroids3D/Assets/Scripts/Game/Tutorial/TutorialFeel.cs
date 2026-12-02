using System;
using UnityEngine;

namespace Game.Tutorial
{
    [Serializable]
    public sealed class TutorialFeel
    {
        [Tooltip("How far the first sector opens zoomed out, as a multiple of the flight camera's rest zoom for the " +
                 "player's hull, when its run row lays it out for the guided opening; tutorial prompts on or off. " +
                 "The camera stays on the ship and narrows back over the flight camera's narrow time from the " +
                 "player's first movement. At 7.5 the whole lead station, 80 units ahead, frames with room on every hull; lower it " +
                 "and the station leaves the opening frame.")]
        [Min(1f)] public float openingZoomScale = 7.5f;

        [Tooltip("Least real seconds the goal card reads before the player's first movement can clear it. The card " +
                 "stays up until that movement however long it takes.")]
        [Min(0f)] public float goalCardSeconds = 3f;

        [Tooltip("Real seconds the sight-cone card shows once the first patrol comes into view. The alarm ends it early.")]
        [Min(0f)] public float patrolCardSeconds = 7f;

        [Tooltip("Real seconds a tutorial prompt step stays up before its unused lines fade and the tutorial moves on. The clock pauses while the companion speaks.")]
        [Min(0f)] public float promptStepSeconds = 10f;

        [Tooltip("Real seconds the waves card shows after the first alarm.")]
        [Min(0f)] public float wavesCardSeconds = 7f;
    }
}
