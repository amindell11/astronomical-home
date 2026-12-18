using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using UnityEngine;

namespace Substrate.Sectors.Elements.Placement
{
    /// <summary>
    /// The guided opening's lead point, derived from the sector's start point and the hero's start heading: the
    /// lead station straight ahead. The sector's mod station owns the choice to lead; every station kind derives
    /// the point here at setup, so all kinds agree whatever their order.
    /// </summary>
    public readonly struct OpeningLayout
    {
        public const float LeadDistance = 130f;

        public readonly Vector2 Start;

        public OpeningLayout(Vector2 start) => Start = start;

        // Session.LoadSector respawns the hero at rotation 0, nose along plane +Y.
        public Vector2 Heading => Vector2.up;

        public Vector2 Station => Start + Heading * LeadDistance;

        /// <summary>The opening of a sector whose mod station leads ahead; null otherwise.</summary>
        public static OpeningLayout? Of(in SectorBuildContext ctx) => Of(ctx.Sector);

        internal static OpeningLayout? Of(Sector sector)
        {
            var spine = sector.Module<PhaseSpineModule>();
            if (spine && spine.GuardedSites) return null;
            var mods = sector.Module<ModStation>();
            return mods && mods.LeadsOpening ? new OpeningLayout(sector.StartPoint) : null;
        }
    }
}
