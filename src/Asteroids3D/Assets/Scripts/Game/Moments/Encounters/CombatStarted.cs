namespace Game.Moments.Encounters
{
    public sealed class CombatStarted : FactionMoment
    {
        public const string StartedSlot = "combat-start";

        /// <summary>A wave after the sector's first, which speaks only on the companion's chance roll.</summary>
        public bool LaterWave { get; }

        public CombatStarted(int sector, string faction, bool laterWave) : base(StartedSlot, sector, faction) =>
            LaterWave = laterWave;
    }
}
