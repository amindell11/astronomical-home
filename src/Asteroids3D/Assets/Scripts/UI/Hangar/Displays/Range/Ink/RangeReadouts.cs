using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class RangeReadouts
    {
        private readonly RangeInk ink;
        private readonly RangeLook look;
        private readonly float width;
        private readonly Vector2[] wedge = new Vector2[3];

        public RangeReadouts(RangeInk ink, RangeLook look, float width)
        {
            this.ink = ink;
            this.look = look;
            this.width = width;
        }

        public string Name { get; private set; } = "";
        public float NameRight { get; private set; }

        public void ClearLabel()
        {
            Name = "";
            NameRight = 0f;
        }

        public void Bar(string name, float frac, bool hot)
        {
            const int cells = 10;
            const float cell = 13f;
            const float pitch = 17f;
            const float height = 16f;
            const float y = 17f;
            var x0 = Place(name, (cells - 1) * pitch + cell);
            var span = Mathf.Clamp01(frac) * cells;
            for (var i = 0; i < cells; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, y, cell, height, look.Unlit);
                var fill = Mathf.Min(span - i, 1f);
                if (fill > 0f) ink.FillRect(x, y, cell * fill, height, hot ? look.Caution : look.Blue);
            }
        }

        public void Ramp(string name, float frac, bool live)
        {
            const float rampWidth = 132f;
            const float height = 22f;
            const float bottom = 35f;
            var x0 = Place(name, rampWidth);
            var share = Mathf.Clamp01(frac);
            if (share > 0f) ink.FillPolygon(Wedge(share), look.Blue);
            ink.StrokePolyline(Wedge(1f), 2f, live ? look.Blue : look.Unlit, true);

            Vector2[] Wedge(float along)
            {
                var x = x0 + rampWidth * along;
                wedge[0] = new Vector2(x0, bottom);
                wedge[1] = new Vector2(x, bottom);
                wedge[2] = new Vector2(x, bottom - height * along);
                return wedge;
            }
        }

        public void Pips(string name, int count, int filled, float returning, float pipWidth, float pitch)
        {
            const float height = 18f;
            const float y = 16f;
            var x0 = Place(name, (count - 1) * pitch + pipWidth);
            for (var i = 0; i < count; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, y, pipWidth, height, look.Unlit);
                var amount = i < filled ? 1f : i == filled ? Mathf.Clamp01(returning) : 0f;
                if (amount <= 0f) continue;
                var lit = i < filled ? look.Blue : look.Leader;
                ink.FillRect(x, y + height * (1f - amount), pipWidth, height * amount, lit);
            }
        }

        // Cells end at the pad; the name ends just left of them.
        private float Place(string name, float span)
        {
            var x0 = width - look.Pad - span;
            Name = name;
            NameRight = x0 - 12f;
            return x0;
        }
    }
}
