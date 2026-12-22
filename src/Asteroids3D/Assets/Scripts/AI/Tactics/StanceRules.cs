namespace AI.Tactics
{
    /// <summary>
    /// JumpOut and LastStand persist until the fight resets. For WithdrawThenJumpOut, a rout,
    /// dwell or budget limit ends a withdraw; an exhausted retreat count precludes another.
    /// </summary>
    public static class StanceRules
    {
        public static StanceMemory Next(in StanceMemory memory, in FightOutlook outlook, Temper t, float dt)
        {
            var next = memory;
            next.stanceSeconds += dt;
            if (next.stance is TacticalStance.JumpOut or TacticalStance.LastStand)
                return next;

            if (next.stance == TacticalStance.Withdraw)
            {
                next.cumulativeWithdrawSeconds += dt;
                if (t.breakBehavior == BreakBehavior.WithdrawThenJumpOut
                    && (outlook.score <= t.routBelow
                        || next.stanceSeconds >= t.withdrawMaxSeconds
                        || next.cumulativeWithdrawSeconds >= t.withdrawBudgetSeconds))
                    return Transition(next, TacticalStance.JumpOut);

                if (next.stanceSeconds >= t.minimumHold && outlook.score >= t.reengageAbove && !outlook.criticalHull)
                    return Transition(next, TacticalStance.Engage);

                return next;
            }

            var rout = t.breakBehavior == BreakBehavior.WithdrawThenJumpOut && outlook.score <= t.routBelow;
            if ((outlook.score <= t.breakBelow || outlook.criticalHull)
                && (next.stanceSeconds >= t.minimumHold || rout || outlook.criticalHull))
            {
                switch (t.breakBehavior)
                {
                    case BreakBehavior.LastStand:
                        return Transition(next, TacticalStance.LastStand);
                    case BreakBehavior.WithdrawThenJumpOut when rout || next.withdrawsTaken >= t.maxWithdraws
                        || next.cumulativeWithdrawSeconds >= t.withdrawBudgetSeconds:
                        return Transition(next, TacticalStance.JumpOut);
                    case BreakBehavior.WithdrawThenJumpOut:
                    case BreakBehavior.WithdrawOnly when !t.commits || next.withdrawsTaken < t.retreats:
                        next.withdrawsTaken++;
                        return Transition(next, TacticalStance.Withdraw);
                }
            }

            if (next.stanceSeconds >= t.minimumHold)
            {
                if (next.stance == TacticalStance.Engage && outlook.score >= t.pressAbove
                    && outlook.targetShieldPct <= t.pressShieldBelow)
                    return Transition(next, TacticalStance.Press);
                if (next.stance == TacticalStance.Press
                    && (outlook.score <= t.pressExitBelow || outlook.targetShieldPct >= t.pressShieldBack))
                    return Transition(next, TacticalStance.Engage);
            }

            return next;
        }

        private static StanceMemory Transition(StanceMemory m, TacticalStance to)
        {
            m.stance = to;
            m.stanceSeconds = 0f;
            return m;
        }
    }
}
