using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class RangeReadouts
    {
        // Cell band on the inset panel's top edge, in the panel's design pixels.
        private const float Top = 18f;
        private const float Height = 14f;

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
            const float cell = 12f;
            const float pitch = 16f;
            var x1 = width - look.Pad;
            var x0 = x1 - (cells - 1) * pitch - cell;
            var lit = hot ? look.Caution : look.Blue;
            var span = Mathf.Clamp01(frac) * cells;
            for (var i = 0; i < cells; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, Top, cell, Height, look.Unlit);
                var fill = span - i;
                if (fill <= 0f) continue;
                if (fill > 1f) fill = 1f;
                ink.FillRect(x, Top, cell * fill, Height, lit);
            }

            Name = name;
            NameRight = x0 - 12f;
        }

        public void Ramp(string name, float frac, bool live)
        {
            const float rampWidth = 132f;
            const float bottom = Top + Height;
            var x1 = width - look.Pad;
            var x0 = x1 - rampWidth;
            if (frac > 0f)
            {
                var x = x0 + rampWidth * Mathf.Clamp01(frac);
                var edge = bottom + (Top - bottom) * ((x - x0) / rampWidth);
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
                new Vector2(x1, Top),
            }, 2f, live ? look.Blue : look.Unlit, true);
            Name = name;
            NameRight = x0 - 12f;
        }

        public void Pips(string name, int count, int filled, float returning, float pipWidth, float pitch)
        {
            var x1 = width - look.Pad;
            var x0 = x1 - (count - 1) * pitch - pipWidth;
            for (var i = 0; i < count; i++)
            {
                var x = x0 + i * pitch;
                ink.FillRect(x, Top, pipWidth, Height, look.Unlit);
                var amount = i < filled ? 1f : i == filled ? Mathf.Clamp01(returning) : 0f;
                if (amount <= 0f) continue;
                var lit = i < filled ? look.Blue : look.Leader;
                ink.FillRect(x, Top + Height * (1f - amount), pipWidth, Height * amount, lit);
            }

            Name = name;
            NameRight = x0 - 12f;
        }
    }
}
