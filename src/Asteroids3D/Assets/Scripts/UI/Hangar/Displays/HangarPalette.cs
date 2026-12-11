using UnityEngine;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The console glasses' colours, one per role, shared by the ship screen and the weapon
    /// terminal. BlueWhite marks a lit primary and filled ship stat bars. Amber marks the
    /// secondary slot. Locked is the only red, for a locked ship.
    /// </summary>
    internal static class HangarPalette
    {
        public static readonly Color Ink = new(.84f, .92f, 1f, 1f);
        public static readonly Color Label = new(.62f, .70f, .78f, 1f);
        public static readonly Color Description = new(.88f, .92f, .97f, 1f);
        public static readonly Color LeaderInk = new(.45f, .58f, .68f, 1f);
        public static readonly Color BlueWhite = new(.62f, .80f, 1f, 1f);
        public static readonly Color Unlit = new(.26f, .31f, .37f, 1f);
        public static readonly Color Locked = new(1f, .42f, .32f, 1f);
        public static readonly Color SecondaryAccent = new(1f, .76f, .34f, 1f);
        public static readonly Color SecondaryIcon = new(1f, .84f, .52f, 1f);
        public static readonly Color SecondaryLeaderInk = new(.68f, .54f, .32f, 1f);
        public static readonly Color HoverBorderPrimary = new(.92f, .97f, 1f, 1f);
        public static readonly Color HoverBorderSecondary = new(1f, .92f, .70f, 1f);
        public static readonly Color HoverFillPrimary = new(.62f, .80f, 1f, .14f);
        public static readonly Color HoverFillSecondary = new(1f, .76f, .34f, .14f);
    }
}
