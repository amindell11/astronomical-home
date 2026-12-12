namespace AI.Tactics
{
    public enum TacticalStance
    {
        Engage,
        Press,
        LastStand,
        Withdraw,
        JumpOut,
    }

    public enum BreakBehavior
    {
        None,
        LastStand,
        WithdrawOnly,
        WithdrawThenJumpOut,
    }

    public struct StanceMemory
    {
        public TacticalStance stance;
        public float stanceSeconds;
        public float cumulativeWithdrawSeconds;
        public int withdrawsTaken;

        public static StanceMemory Initial(float minimumHold) =>
            new() { stance = TacticalStance.Engage, stanceSeconds = minimumHold };
    }
}
