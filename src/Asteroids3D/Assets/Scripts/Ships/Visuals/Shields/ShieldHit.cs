using UnityEngine;

namespace Ships.Visuals.Shields
{
    public readonly struct ShieldHit
    {
        public readonly RimPoint Entry;

        /// <summary>Unit direction from the hit back toward where the shot came from, in shield space.</summary>
        public readonly Vector2 Back;

        /// <summary>How far the hit throws its chips, in chip throws: 1 is the drawn distance.</summary>
        public readonly float Force;

        public ShieldHit(RimPoint entry, Vector2 back, float force)
        {
            Entry = entry;
            Back = back;
            Force = force;
        }
    }
}
