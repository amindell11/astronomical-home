using System;
using System.Collections.Generic;
using Game.Player.Recorders;

namespace Game.Runs
{
    /// <summary>
    /// The pick screens, sector rows and dev-override tags of one open run. The host notes them
    /// as the run goes and reads them once into the run record. Dev tags dedupe and read in ordinal order.
    /// </summary>
    public sealed class RunCourse
    {
        private readonly List<PickRow> picks = new();
        private readonly List<SectorRow> sectors = new();
        private readonly SortedSet<string> dev = new(StringComparer.Ordinal);
        private SectorRow row;
        private float start;

        public bool IsOpen { get; private set; }

        public IReadOnlyList<PickRow> Picks => picks;

        public IReadOnlyList<SectorRow> Sectors => sectors;

        public IReadOnlyCollection<string> Dev => dev;

        public void NoteDev(string tag) => dev.Add(tag);

        public void NotePick(string kind, int sectorNumber, float seconds, IReadOnlyList<string> offered,
            string taken, string replaced)
        {
            picks.Add(new PickRow
            {
                kind = kind,
                sector = sectorNumber,
                seconds = seconds,
                offered = new List<string>(offered),
                taken = taken,
                replaced = replaced,
            });
        }

        public void Enter(int sectorNumber, float now, float hull, float shield)
        {
            if (IsOpen) throw new InvalidOperationException("A sector row is already open.");
            IsOpen = true;
            start = now;
            row = new SectorRow { sector = sectorNumber, hullIn = hull, shieldIn = shield };
        }

        public void End(float now, int kills, float hull, float shield, bool eliteMet, bool eliteBeaten,
            ShieldRecovery.Tally recovery)
        {
            if (!IsOpen) throw new InvalidOperationException("No sector row is open.");
            IsOpen = false;
            row.seconds = now - start;
            row.kills = kills;
            row.hullOut = hull;
            row.shieldOut = shield;
            row.eliteMet = eliteMet;
            row.eliteBeaten = eliteBeaten;
            row.regenSeconds = recovery.RegenSeconds;
            row.regenStarts = recovery.RegenStarts;
            row.shieldRefills = recovery.ShieldRefills;
            row.shieldRestored = recovery.ShieldRestored;
            row.shieldDownSeconds = recovery.ShieldDownSeconds;
            row.contestedRegenSeconds = recovery.ContestedRegenSeconds;
            row.contestedShieldRestored = recovery.ContestedShieldRestored;
            sectors.Add(row);
        }
    }
}
