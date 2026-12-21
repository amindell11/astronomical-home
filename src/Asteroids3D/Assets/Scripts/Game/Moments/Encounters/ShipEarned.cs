using Game.Runs;

namespace Game.Moments.Encounters
{
    public sealed class ShipEarned : FactionMoment
    {
        public const string EarnedSlot = "ship-unlocked";

        public string Chassis { get; }
        public bool FirstOfAny { get; }

        public ShipEarned(ShipUnlocked unlocked) : base(EarnedSlot, unlocked.SectorIndex + 1, unlocked.FactionId)
        {
            Chassis = unlocked.Chassis;
            FirstOfAny = unlocked.FirstOfAny;
            Fact("ship", Chassis);
        }
    }
}
