using Ships.Registry;
using Substrate.Sectors.Elements.Elites;

namespace Game.Moments.Encounters
{
    public sealed class EliteAnnounced : FactionMoment
    {
        public const string AnnouncedSlot = "elite-announced";

        public ShipId Ship { get; }

        public EliteAnnounced(EliteMoment moment) : base(AnnouncedSlot, moment.SectorIndex + 1, moment.FactionId) =>
            Ship = moment.Ship;
    }
}
