using Ships.Registry;

namespace Game.Moments.Encounters
{
    public sealed class PatrolSilenced : FactionMoment
    {
        public const string SilencedSlot = "patrol-silenced";

        public ShipId Patrol { get; }

        public PatrolSilenced(int sector, string faction, ShipId patrol) : base(SilencedSlot, sector, faction) =>
            Patrol = patrol;
    }
}
