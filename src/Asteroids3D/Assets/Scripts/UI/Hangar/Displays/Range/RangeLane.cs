using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// Design-pixel geometry of one range glass. Sixty game units span the width left after the
    /// muzzle inset and the right margin, so a wider glass is more pixels per unit.
    /// </summary>
    internal sealed class RangeLane
    {
        public const float Units = 60f;

        private readonly RangeLook look;

        public RangeLane(RangeLook look, float width)
        {
            this.look = look;
            Ppu = (width - look.LaneX0 - look.RightMargin) / Units;
        }

        public float Ppu { get; }
        public float X(float units) => look.LaneX0 + units * Ppu;
        public float Y(float units) => look.LaneY + units * Ppu;
        public Vector2 At(float along, float across = 0f) => new(X(along), Y(across));
    }
}
