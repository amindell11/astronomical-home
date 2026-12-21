using System.Collections.Generic;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>A staged target's nose along the lane: each shove adds speed, then the hull coasts under its drag.</summary>
    internal sealed class CoastingTarget
    {
        private struct Leg
        {
            public float Time;
            public float Nose;
            public float Speed;
        }

        private readonly List<Leg> legs = new();
        private readonly float drag;

        public CoastingTarget(float nose, float drag)
        {
            this.drag = drag;
            legs.Add(new Leg { Time = -1f, Nose = nose });
        }

        public float At(float time)
        {
            var leg = LegAt(time);
            return leg.Nose + StagedHull.Coast(leg.Speed, drag, time - leg.Time);
        }

        public void Shove(float time, float speed)
        {
            var leg = LegAt(time);
            var carried = leg.Speed * Mathf.Exp(-drag * (time - leg.Time));
            legs.Add(new Leg { Time = time, Nose = At(time), Speed = carried + speed });
        }

        private Leg LegAt(float time)
        {
            var i = legs.Count - 1;
            while (time < legs[i].Time) i--;
            return legs[i];
        }
    }
}
