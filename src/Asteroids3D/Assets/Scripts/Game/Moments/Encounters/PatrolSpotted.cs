using Ships.Registry;

namespace Game.Moments.Encounters
{
    public sealed class PatrolSpotted : FactionMoment
    {
        public const string SpottedSlot = "patrol-spotted";

        public ShipId Patrol { get; }

        public PatrolSpotted(int sector, string faction, ShipId patrol) : base(SpottedSlot, sector, faction) =>
            Patrol = patrol;
    }
}
