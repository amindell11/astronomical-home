using Ships.Registry;
using Substrate.Sectors.Elements.Elites;

namespace Game.Moments.Encounters
{
    public sealed class EliteBeaten : FactionMoment
    {
        public const string BeatenSlot = "elite-beaten";

        public ShipId Ship { get; }

        public EliteBeaten(EliteMoment moment) : base(BeatenSlot, moment.SectorIndex + 1, moment.FactionId) =>
            Ship = moment.Ship;
    }
}
