using UnityEngine;

namespace AI.Tactics
{
    /// <summary>
    /// A local fight score in [-1, 1] and its weighted contributions. <see cref="StanceRules"/>
    /// consumes the score and the critical-hull override without consulting the scene.
    /// </summary>
    public readonly struct FightOutlook
    {
        public readonly float score;
        public readonly float selfTerm;
        public readonly float targetTerm;
        public readonly float allyTerm;
        public readonly float leaderTerm;
        public readonly bool criticalHull;

        public FightOutlook(float score, float selfTerm, float targetTerm, float allyTerm, float leaderTerm,
            bool criticalHull)
        {
            this.score = score;
            this.selfTerm = selfTerm;
            this.targetTerm = targetTerm;
            this.allyTerm = allyTerm;
            this.leaderTerm = leaderTerm;
            this.criticalHull = criticalHull;
        }

        public static FightOutlook Evaluate(in Situation s, Temper t)
        {
            var selfVitals = Mathf.Clamp01(s.selfHasShield ? 0.5f * s.hullPct + 0.5f * s.shieldPct : s.hullPct);
            var selfSignal = selfVitals * 2f - 1f;
            var targetVitals = Mathf.Clamp01(s.hasTarget
                ? (s.targetHasShield ? 0.5f * s.targetHullPct + 0.5f * s.targetShieldPct : s.targetHullPct)
                : 1f);
            var targetSignal = 1f - targetVitals * 2f;
            var allySignal = s.nearbyAllies <= 0
                ? -0.35f
                : Mathf.Min(1f, 0.25f + (s.nearbyAllies - 1) * 0.35f);
            var leaderSignal = s.leaderState switch
            {
                LeaderState.Alive => 0.25f,
                LeaderState.Lost => -Mathf.Lerp(1f, 0.4f,
                    Mathf.Clamp01(s.secondsSinceLeaderLost / Mathf.Max(0.1f, t.leaderShockDecaySeconds))),
                _ => 0f,
            };

            var selfTerm = t.outlookSelfWeight * selfSignal;
            var targetTerm = t.outlookTargetWeight * targetSignal;
            var allyTerm = t.outlookAllyWeight * allySignal;
            var leaderTerm = t.outlookLeaderWeight * leaderSignal;
            var score = Mathf.Clamp(selfTerm + targetTerm + allyTerm + leaderTerm + t.outlookNerveBias, -1f, 1f);
            var criticalHull = t.criticalHullPct > 0f && s.hullPct * 100f < t.criticalHullPct
                && (!s.hasTarget || targetVitals > 0.15f);
            return new FightOutlook(score, selfTerm, targetTerm, allyTerm, leaderTerm, criticalHull);
        }
    }
}
