using UnityEngine;

namespace Substrate.Sectors.Elements.Placement
{
    /// <summary>
    /// The guided opening's shared points, derived from the sector's start point and the hero's start heading:
    /// the lead station straight ahead and the cover rock beside the midpoint of the route to it. The stations,
    /// the asteroid field and the hunt each derive their piece here at setup, so they agree whatever their order.
    /// </summary>
    public readonly struct OpeningLayout
    {
        public const float LeadDistance = 80f;
        public const float CoverOffset = 10f;

        // Session.LoadSector respawns the hero at rotation 0, nose along plane +Y.
        public static readonly Vector2 StartHeading = Vector2.up;

        public readonly Vector2 Start;

        public OpeningLayout(Vector2 start) => Start = start;

        public Vector2 Heading => StartHeading;

        /// <summary>Square to the route, toward the cover rock's side.</summary>
        public Vector2 CoverSide => new(-Heading.y, Heading.x);

        public Vector2 Station => Start + Heading * LeadDistance;

        public Vector2 Cover => Start + Heading * (LeadDistance * .5f) + CoverSide * CoverOffset;

        /// <summary>The opening of a sector whose run row asks for it; null otherwise.</summary>
        public static OpeningLayout? Of(in SectorBuildContext ctx) =>
            ctx.Row.openingLayout ? new OpeningLayout(ctx.Sector.StartPoint) : null;
    }
}
