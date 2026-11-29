using System;
using System.Collections.Generic;
using System.Globalization;
using Ships;

namespace Game.Moments.Encounters
{
    /// <summary>
    /// A sector's first wave always frames the rival up close. Until the player has earned the faction's
    /// ship it speaks the rival's warning, and after that it speaks an ordinary combat start.
    /// </summary>
    public sealed class RivalIntroduced : IRunMoment
    {
        public const string IntroducedSlot = "rival-introduced";

        /// <summary>1-based.</summary>
        public int Sector { get; }
        public string Faction { get; }
        public Ship Rival { get; }
        public bool FactionShipEarned { get; }
        public string Slot => FactionShipEarned ? CombatStarted.StartedSlot : IntroducedSlot;
        public IReadOnlyDictionary<string, string> Facts { get; }

        public RivalIntroduced(int sector, string faction, Ship rival, bool factionShipEarned)
        {
            if (faction == null) throw new ArgumentNullException(nameof(faction));
            Sector = sector;
            Faction = faction;
            Rival = rival;
            FactionShipEarned = factionShipEarned;
            Facts = new Dictionary<string, string>
            {
                ["sector"] = sector.ToString(CultureInfo.InvariantCulture),
                ["faction"] = faction
            };
        }
    }
}
