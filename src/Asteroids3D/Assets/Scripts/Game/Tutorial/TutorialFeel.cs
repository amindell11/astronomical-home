using System;
using UnityEngine;

namespace Game.Tutorial
{
    [Serializable]
    public sealed class TutorialFeel
    {
        [Tooltip("Least real seconds the goal card reads before the player's first movement can clear it, unless " +
                 "the first patrol is in view and its sight-cone card needs the spot. The card stays up until that " +
                 "movement however long it takes.")]
        [Min(0f)] public float goalCardSeconds = 3f;

        [Tooltip("Real seconds the sight-cone card shows once the first patrol comes into view. The alarm ends it early.")]
        [Min(0f)] public float patrolCardSeconds = 7f;

        [Tooltip("Real seconds a tutorial prompt step stays up before its unused lines fade and the tutorial moves on. The clock pauses while the companion speaks.")]
        [Min(0f)] public float promptStepSeconds = 10f;

        [Tooltip("Real seconds the waves card shows after the first alarm.")]
        [Min(0f)] public float wavesCardSeconds = 7f;
    }
}
