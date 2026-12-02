namespace AI.Strategy
{
    /// <summary>One decision's six lanes. A transport, not a union — the flight routes each lane to its own consumer and keeps nothing. The fire lanes are strategic engage gates; a weapon fires only when the MPC's engagePrimary and the Gunner's gunsight both agree. Jump asks the ship to leave the sector. Keystone says how the ship may use its keystone. Recall asks for a lost target back.</summary>
    public readonly struct BrainDecision
    {
        public readonly NavObjective nav;
        public readonly bool engagePrimary;
        public readonly bool engageSecondary;
        public readonly KeystoneUse keystone;
        public readonly bool jump;
        public readonly bool recall;

        public BrainDecision(in NavObjective nav, bool engagePrimary = false,
            bool engageSecondary = false, KeystoneUse keystone = KeystoneUse.OnSight, bool jump = false, bool recall = false)
        {
            this.nav = nav;
            this.engagePrimary = engagePrimary;
            this.engageSecondary = engageSecondary;
            this.keystone = keystone;
            this.jump = jump;
            this.recall = recall;
        }
    }
}
