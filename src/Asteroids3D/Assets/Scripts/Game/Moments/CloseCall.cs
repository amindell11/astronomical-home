using UnityEngine;

namespace Game.Moments
{
    public sealed class CloseCall : SectorMoment
    {
        public const string CloseCallSlot = "close-call";

        /// <summary>The hull fraction left after the hit, 0 to 1.</summary>
        public float Hull { get; }

        public CloseCall(int sector, float hull) : base(CloseCallSlot, sector)
        {
            Hull = hull;
            Fact("hull", Mathf.RoundToInt(hull * 100f));
        }
    }
}
