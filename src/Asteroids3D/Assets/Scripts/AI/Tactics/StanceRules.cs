using UnityEngine;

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
            dt = Mathf.Max(0f, dt);
            next.stanceSeconds += dt;
            if (next.stance == TacticalStance.Withdraw)
                next.cumulativeWithdrawSeconds += dt;

            if (next.stance is TacticalStance.JumpOut or TacticalStance.LastStand)
                return next;

            if (next.stance == TacticalStance.Withdraw)
            {
                if (t.breakBehavior == BreakBehavior.WithdrawThenJumpOut
                    && (outlook.score <= t.routBelow
                        || next.stanceSeconds >= t.withdrawMaxSeconds
                        || next.cumulativeWithdrawSeconds >= t.withdrawBudgetSeconds))
                    return Transition(next, TacticalStance.JumpOut);

                if (next.stanceSeconds >= t.minimumHold && outlook.score >= t.reengageAbove && !outlook.criticalHull)
                    return Transition(next, TacticalStance.Engage);

                return next;
            }

            if (t.breakBehavior != BreakBehavior.None)
            {
                var wantsBreak = outlook.score <= t.breakBelow || outlook.criticalHull;
                var urgentRout = t.breakBehavior == BreakBehavior.WithdrawThenJumpOut && outlook.score <= t.routBelow;
                if (wantsBreak && (next.stanceSeconds >= t.minimumHold || urgentRout || outlook.criticalHull))
                {
                    if (t.breakBehavior == BreakBehavior.LastStand)
                        return Transition(next, TacticalStance.LastStand);
                    if (t.breakBehavior == BreakBehavior.WithdrawThenJumpOut)
                    {
                        if (urgentRout || next.withdrawsTaken >= t.maxWithdraws
                            || next.cumulativeWithdrawSeconds >= t.withdrawBudgetSeconds)
                            return Transition(next, TacticalStance.JumpOut);
                        next.withdrawsTaken++;
                        return Transition(next, TacticalStance.Withdraw);
                    }

                    if (t.breakBehavior == BreakBehavior.WithdrawOnly
                        && (!t.commits || next.withdrawsTaken < t.retreats))
                    {
                        next.withdrawsTaken++;
                        return Transition(next, TacticalStance.Withdraw);
                    }
                }
            }

            if (next.stanceSeconds >= t.minimumHold)
            {
                if (next.stance == TacticalStance.Engage && outlook.score >= t.pressAbove)
                    return Transition(next, TacticalStance.Press);
                if (next.stance == TacticalStance.Press && outlook.score <= t.pressExitBelow)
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
