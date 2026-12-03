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
            Width = width;
            Ppu = (width - look.LaneX0 - look.RightMargin) / Units;
        }

        public float Width { get; }
        public float Ppu { get; }
        // The top glass loses its first fifth along the upper edge.
        public float CautionX => Width * .2f;

        public float X(float units) => look.LaneX0 + units * Ppu;

        public float Y(float units) => look.LaneY + units * Ppu;

        public float FloorY => look.FloorY;
    }
}
