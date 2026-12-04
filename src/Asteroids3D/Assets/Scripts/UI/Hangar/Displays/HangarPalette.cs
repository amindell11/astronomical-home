using UnityEngine;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The console glasses' colours, one per role. Accent marks only what is selected or live;
    /// Caution and Enemy are the only reds.
    /// </summary>
    internal static class HangarPalette
    {
        public static readonly Color Ink = Hex(0xD6EBFF);
        public static readonly Color Body = Hex(0xAFC0D3);
        public static readonly Color Label = Hex(0x7F97AF);
        public static readonly Color Dim = Hex(0x55697F);
        public static readonly Color Accent = Hex(0x9ECCFF);
        public static readonly Color Hair = Hex(0x1E3554);
        public static readonly Color Panel = Hex(0x07132A);
        public static readonly Color Selected = Hex(0x0C1F3F);
        public static readonly Color Unlit = Hex(0x24364D);
        public static readonly Color Caution = Hex(0xFF6A53);
        public static readonly Color GlassDark = Hex(0x040A18);

        private static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
