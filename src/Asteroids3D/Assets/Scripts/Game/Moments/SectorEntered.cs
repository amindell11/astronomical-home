namespace Game.Moments
{
    public sealed class SectorEntered : FactionMoment
    {
        public const string SectorSlot = "sector-entered";

        public SectorEntered(int sector, string faction) : base(SectorSlot, sector, faction) { }
    }
}
