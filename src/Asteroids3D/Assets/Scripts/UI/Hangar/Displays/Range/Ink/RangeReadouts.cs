using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class RangeReadouts
    {
        private readonly RangeInk ink;
        private readonly RangeLook look;
        private readonly float width;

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
            var x1 = width - look.Pad;
            var x0 = x1 - (cells - 1) * pitch - cell;
            var lit = hot ? look.Caution : look.Blue;
            var span = Mathf.Clamp01(frac) * cells;
            for (var i = 0; i < cells; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, y, cell, height, look.Unlit);
                var fill = span - i;
                if (fill <= 0f) continue;
                if (fill > 1f) fill = 1f;
                ink.FillRect(x, y, cell * fill, height, lit);
            }

            Name = name;
            NameRight = x0 - 12f;
        }

        public void Ramp(string name, float frac, bool live)
        {
            const float rampWidth = 132f;
            const float height = 22f;
            const float bottom = 35f;
            var x1 = width - look.Pad;
            var x0 = x1 - rampWidth;
            var top = bottom - height;
            if (frac > 0f)
            {
                var x = x0 + rampWidth * Mathf.Clamp01(frac);
                var edge = bottom + (top - bottom) * ((x - x0) / rampWidth);
                ink.FillPolygon(new[]
                {
                    new Vector2(x0, bottom),
                    new Vector2(x, bottom),
                    new Vector2(x, edge),
                }, look.Blue);
            }

            ink.StrokePolyline(new[]
            {
                new Vector2(x0, bottom),
                new Vector2(x1, bottom),
                new Vector2(x1, top),
            }, 2f, live ? look.Blue : look.Unlit, true);
            Name = name;
            NameRight = x0 - 12f;
        }

        public void Pips(string name, int count, int filled, float returning, float pipWidth, float pitch)
        {
            const float height = 18f;
            const float y = 16f;
            var x1 = width - look.Pad;
            var x0 = x1 - (count - 1) * pitch - pipWidth;
            for (var i = 0; i < count; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, y, pipWidth, height, look.Unlit);
                var amount = i < filled ? 1f : i == filled ? Mathf.Clamp01(returning) : 0f;
                if (amount <= 0f) continue;
                var lit = i < filled ? look.Blue : look.Leader;
                ink.FillRect(x, y + height * (1f - amount), pipWidth, height * amount, lit);
            }

            Name = name;
            NameRight = x0 - 12f;
        }
    }
}
