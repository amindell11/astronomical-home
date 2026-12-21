using Ships;

namespace Game.Moments.Encounters
{
    /// <summary>
    /// A sector's first wave always frames the rival up close. Until the player has earned the faction's
    /// ship it speaks the rival's warning, and after that it speaks an ordinary combat start.
    /// </summary>
    public sealed class RivalIntroduced : FactionMoment
    {
        public const string IntroducedSlot = "rival-introduced";

        public Ship Rival { get; }

        public RivalIntroduced(int sector, string faction, Ship rival, bool factionShipEarned)
            : base(factionShipEarned ? CombatStarted.StartedSlot : IntroducedSlot, sector, faction) => Rival = rival;
    }
}
