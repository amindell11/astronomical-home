namespace Objectives.Presentation
{
    /// <summary>
    /// What the HUD reads while a sector's hunt holds its opening lull.
    /// Searching and Spotted count the search clock, Coming the gap after the alarm.
    /// Held is a guided-opening hunt waiting for the first pick, with no clock, and that band shows nothing.
    /// </summary>
    public enum HuntReading { None, Searching, Spotted, Coming, Held }

    public enum PhaseCaption { NextWave, Lull, EliteIn, ClearHostiles, Extraction }

    /// <summary>
    /// What the HUD reads for the sector clock. SecondsLeft counts down the immediate event the
    /// caption names, except during a hunt reading, which keeps the search clock or the gap.
    /// Elite is set when the sector ends at an elite.
    /// </summary>
    public readonly struct SectorPhaseProgress
    {
        public int Index { get; }
        public int Count { get; }
        public float SecondsLeft { get; }
        public bool ExtractionOpen { get; }
        public HuntReading Hunt { get; }
        public float SpottedFill { get; }
        public float BeaconFill { get; }
        public bool BeaconExpiring { get; }
        public PhaseCaption Caption { get; }
        public bool Elite { get; }
        public RelayObjectiveProgress Relay { get; }
        public GuardedSiteObjectiveProgress GuardedSite { get; }

        public SectorPhaseProgress(int index, int count, float secondsLeft, bool extractionOpen,
            HuntReading hunt = HuntReading.None, float spottedFill = 0f, float beaconFill = 1f,
            bool beaconExpiring = false, PhaseCaption caption = PhaseCaption.NextWave, bool elite = false,
            RelayObjectiveProgress relay = default, GuardedSiteObjectiveProgress guardedSite = default)
        {
            Index = index;
            Count = count;
            SecondsLeft = secondsLeft;
            ExtractionOpen = extractionOpen;
            Hunt = hunt;
            SpottedFill = spottedFill;
            BeaconFill = beaconFill;
            BeaconExpiring = beaconExpiring;
            Caption = caption;
            Elite = elite;
            Relay = relay;
            GuardedSite = guardedSite;
        }
    }
}
