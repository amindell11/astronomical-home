namespace Game.Moments.Encounters
{
    /// <summary>
    /// A wave's rival died with its minions still flying, so its lines say what the minions do next:
    /// Veil withdraw to regroup, Shoal jump out, Bastion make their last stand.
    /// </summary>
    public sealed class RivalFell : FactionMoment
    {
        public const string FellSlot = "rival-fell";

        public RivalFell(int sector, string faction) : base(FellSlot, sector, faction) { }
    }
}
