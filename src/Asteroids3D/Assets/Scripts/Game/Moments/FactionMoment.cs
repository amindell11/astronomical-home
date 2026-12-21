using System;

namespace Game.Moments
{
    public abstract class FactionMoment : SectorMoment
    {
        protected FactionMoment(string slot, int sector, string faction) : base(slot, sector)
        {
            Faction = faction ?? throw new ArgumentNullException(nameof(faction));
            Fact("faction", faction);
        }

        public string Faction { get; }
    }
}
