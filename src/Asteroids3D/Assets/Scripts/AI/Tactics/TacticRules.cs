using System;
using UnityEngine;

namespace AI.Tactics
{
    public enum Tactic
    {
        AttackRun,
        Flank,
        StandOff,
        BreakOff,
        FallBack,
        Charge,
        Ambush,
        HoldLine,
        MineRun,
    }

    /// <summary>
    /// Situation in, tactic out, at each brain recompute. The wounded last stand, jump out, break off and
    /// fall back come before any other rule, then a mine layer's attack run on a stalled target and its
    /// mine run, then ambush, then hold the line, and turn cautious reads a full nerve. A tactic holds while
    /// the reason it was picked holds, a home tactic also while the rules still pick it, and always for the
    /// minimum hold; once it ends, the ordered rules pick again. The mine run's live mine counts only for
    /// the seconds since its drop that the brain hands in.
    /// https://github.com/amindell11/astronomical-home/issues/1349
    /// </summary>
    public static class TacticRules
    {
        public static Tactic Next(Tactic current, float heldSeconds, in Situation situation,
            TacticsSettings settings, bool wounded, float secondsSinceDrop = float.PositiveInfinity) =>
            heldSeconds < settings.minimumHold
            || Holds(current, heldSeconds, situation, settings, wounded, secondsSinceDrop)
                ? current
                : Pick(situation, settings, wounded, secondsSinceDrop);

        private static Tactic Pick(in Situation situation, TacticsSettings settings, bool wounded,
            float secondsSinceDrop)
        {
            if (wounded && settings.wounded == WoundedResponse.LastStand) return Tactic.Charge;
            if (wounded && settings.wounded == WoundedResponse.JumpOut) return Tactic.BreakOff;
            if (wounded && settings.wounded == WoundedResponse.BreakOff) return Tactic.BreakOff;
            if (wounded && settings.wounded == WoundedResponse.FallBack) return Tactic.FallBack;
            if (settings.laysMines && situation.hasTarget && situation.targetStalled) return Tactic.AttackRun;
            if (settings.laysMines && situation.hasTarget
                && (situation.mineReady && (situation.selfConcealed || situation.kitReady)
                    || BaitsWithMine(situation, settings, secondsSinceDrop)))
                return Tactic.MineRun;
            if (settings.ambushes && situation.hasTarget && (situation.selfConcealed || situation.kitReady))
                return Tactic.Ambush;
            if (settings.holdsLine && situation.hasLeader && situation.hasTarget) return Tactic.HoldLine;
            var nerve = wounded && settings.wounded == WoundedResponse.TurnCautious ? 100f : settings.nerveShield;
            var shield = situation.shieldPct * 100f;
            if (situation.alliesInLane > 0 || (situation.exposed && Shies(shield, nerve)))
                return situation.openSide != Vector2.zero ? Tactic.Flank : Tactic.StandOff;
            return settings.home;
        }

        // Strictly below, so 0 always presses; 100 must shy at a full shield too.
        private static bool Shies(float shield, float nerve) => nerve >= 100f || shield < nerve;

        private static bool BaitsWithMine(in Situation situation, TacticsSettings settings, float secondsSinceDrop) =>
            situation.mineLive && secondsSinceDrop < settings.mineHold;

        private static bool Holds(Tactic tactic, float heldSeconds, in Situation situation, TacticsSettings settings,
            bool wounded, float secondsSinceDrop)
        {
            var reason = tactic switch
            {
                Tactic.Charge => wounded && settings.wounded == WoundedResponse.LastStand,
                Tactic.BreakOff => wounded && (settings.wounded == WoundedResponse.BreakOff
                    || settings.wounded == WoundedResponse.JumpOut),
                Tactic.FallBack => wounded && settings.wounded == WoundedResponse.FallBack,
                Tactic.Ambush => settings.ambushes && (situation.selfConcealed || heldSeconds < settings.ambushHold),
                Tactic.HoldLine => settings.holdsLine && situation.hasLeader && !wounded,
                Tactic.Flank => situation.openSide != Vector2.zero && (situation.alliesInLane > 0 || situation.exposed),
                Tactic.StandOff => situation.openSide == Vector2.zero
                    && (situation.alliesInLane > 0 || situation.inTargetsCone),
                // No reason of its own, so a non-home attack run ends with the minimum hold.
                Tactic.AttackRun => false,
                Tactic.MineRun => settings.laysMines && situation.hasTarget && !situation.targetStalled
                    && (situation.selfConcealed || situation.mineReady && situation.kitReady
                        || BaitsWithMine(situation, settings, secondsSinceDrop)),
                _ => throw new ArgumentOutOfRangeException(nameof(tactic), tactic, null),
            };
            return reason || (tactic == settings.home && Pick(situation, settings, wounded, secondsSinceDrop) == tactic);
        }
    }
}
