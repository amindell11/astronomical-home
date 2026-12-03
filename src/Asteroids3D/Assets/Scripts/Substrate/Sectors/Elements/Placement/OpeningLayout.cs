using UnityEngine;

namespace Substrate.Sectors.Elements.Placement
{
    /// <summary>
    /// The guided opening's lead point, derived from the sector's start point and the hero's start heading: the
    /// lead station straight ahead. The stations derive it here at setup, so every kind agrees whatever its order.
    /// </summary>
    public readonly struct OpeningLayout
    {
        public const float LeadDistance = 80f;

        public readonly Vector2 Start;

        public OpeningLayout(Vector2 start) => Start = start;

        // Session.LoadSector respawns the hero at rotation 0, nose along plane +Y.
        public Vector2 Heading => Vector2.up;

        public Vector2 Station => Start + Heading * LeadDistance;

        /// <summary>The opening of a sector whose dealt pacing asks for it; null otherwise.</summary>
        public static OpeningLayout? Of(in SectorBuildContext ctx) =>
            ctx.Dealt.Pacing.OpeningLayout ? new OpeningLayout(ctx.Sector.StartPoint) : null;
    }
}
