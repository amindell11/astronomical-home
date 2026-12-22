using System;
using UnityEngine;

namespace AI.Tactics
{
    /// <summary>An authored pilot's policy: outlook weights, stance thresholds, roam, and the
    /// wave flags the director reads.</summary>
    [CreateAssetMenu(fileName = "Temper", menuName = "AI/Temper")]
    public class Temper : ScriptableObject
    {
        [Tooltip("With a dead target, circle the wreck for a few laps before wandering. Off, a dead target wanders from the start. A lost target is circled either way.")]
        public bool circlesWreck = true;

        [Header("Fight Outlook")]
        [Tooltip("What a bad outlook may become. None stays in the fight and may only press. Last stand closes and never leaves. Withdraw only falls back, guns cold, and can return. Withdraw then jump out falls back and, once routed or out of withdraws, leaves the sector.")]
        public BreakBehavior breakBehavior = BreakBehavior.None;
        [Tooltip("Weight on this ship's own vitals in the outlook score. Shielded ships average shield and hull; unshielded ships read hull alone. The signal runs from -1 at empty to +1 at full. 0 ignores its own damage. Raising it makes a hurt ship break sooner. Range 0 to 2.")]
        [Range(0f, 2f)] public float outlookSelfWeight = 0.5f;
        [Tooltip("Weight on the target's vitals. A healthy target pulls the score down; a near-dead target pulls it up. 0 ignores how hurt the target is. Raising it makes a ship stay on a weak target and break off a healthy one. Range 0 to 2.")]
        [Range(0f, 2f)] public float outlookTargetWeight = 0.35f;
        [Tooltip("Weight on allies within this ship's sight range. None nearby pulls the score down; each extra ally raises it, capped at +1. 0 ignores the pack. Raising it makes a lone ship break and a packed one stay. Range 0 to 2.")]
        [Range(0f, 2f)] public float outlookAllyWeight = 0.35f;
        [Tooltip("Weight on the leader. Alive adds a quarter of this weight. Lost subtracts from a full weight down toward 0.4 as the shock decays. None adds nothing. Raising it makes a lost leader break the ship harder, and an alive leader hold it. Range 0 to 2.")]
        [Range(0f, 2f)] public float outlookLeaderWeight = 0.4f;
        [Tooltip("Constant added to the outlook score after the four weights, in score points from -1 to +1. Positive nerve keeps a ship fighting; negative nerve makes it break. 0 adds nothing.")]
        [Range(-1f, 1f)] public float outlookNerveBias = 0.2f;
        [Tooltip("Seconds the shock of a lost leader takes to fade from a full penalty toward 0.4 of that penalty. Shorter makes the ship recover its nerve sooner after the leader dies. Longer keeps the break pressure on. At least 0.1.")]
        [Min(0.1f)] public float leaderShockDecaySeconds = 12f;
        [Tooltip("Hull percent below which the ship treats the fight as critical and may break without waiting out its hold, unless the target is already near death (combined vitals at or under 0.15). 0 disables the override. Raising it makes a still-healthy hull count as critical. Range 0 to 100.")]
        [Range(0f, 100f)] public float criticalHullPct;

        [Header("Stance Transitions")]
        [Tooltip("Seconds a ship holds its stance before a normal transition. Longer makes decisions more persistent; a rout or critical hull can interrupt a stance hold. Range 0 or more.")]
        [Min(0f)] public float minimumHold = 2f;
        [Tooltip("Outlook score at or under which the ship wants to break, from -1 to +1. Raising it makes the ship break while the fight still looks even. Lowering it waits for a worse read. A rout sits at or under this.")]
        [Range(-1f, 1f)] public float breakBelow = -0.2f;
        [Tooltip("Outlook score at or under which a withdraw-then-jump-out ship skips the withdraw and leaves, or leaves from a withdraw already in progress. Deeper (lower) than break below. Raising it makes a mild break into a rout. Range -1 to +1.")]
        [Range(-1f, 1f)] public float routBelow = -0.65f;
        [Tooltip("Outlook score at or over which a withdrawing ship returns to the fight, once it has held and its hull is not critical. Must sit at or above break below, so a score between them holds the withdraw. Raising it makes the return harder. Range -1 to +1.")]
        [Range(-1f, 1f)] public float reengageAbove = 0.1f;
        [Tooltip("Outlook score at or over which an engaging ship starts to press, once it has held and the target's shield is at or under press shield below. Higher than the exit below, so the band between them holds the current press. Raising it makes pressing rarer; above 1 disables press. Range -1 to 1.5.")]
        [Range(-1f, 1.5f)] public float pressAbove = 0.6f;
        [Tooltip("Outlook score at or under which a pressing ship drops back to engage, once it has held. Lower than press above. Raising it makes the ship drop the press sooner. Range -1 to 1.5.")]
        [Range(-1f, 1.5f)] public float pressExitBelow = 0.3f;
        [Tooltip("Target shield percent at or under which an engaging ship may start to press, once it has held and its outlook score is at or over press above. An unshielded target reads 0. Raising it lets a ship press while more of the shield remains; lowering it waits until the shield is nearly gone. Range 0 to 100.")]
        [Range(0f, 100f)] public float pressShieldBelow = 5f;
        [Tooltip("Target shield percent at or over which a pressing ship drops back to engage, once it has held. Must sit above press shield below, so a shield between them holds the press. Raising it keeps the press until more of the shield is back; lowering it drops the press sooner. Range 0 to 100.")]
        [Range(0f, 100f)] public float pressShieldBack = 30f;
        [Tooltip("Seconds one withdraw may last before a withdraw-then-jump-out ship leaves the sector. Shorter cuts the fall-back short. Longer lets it kite. At least 0.5.")]
        [Min(0.5f)] public float withdrawMaxSeconds = 3.5f;
        [Tooltip("Seconds of withdraw, summed across every fall-back this fight. A withdraw-then-jump-out ship jumps out once it spends this budget. Shorter spends the budget faster. At least 0.5.")]
        [Min(0.5f)] public float withdrawBudgetSeconds = 6f;
        [Tooltip("Withdraws a withdraw-then-jump-out ship may take before the next break leaves the sector. 1 allows a single fall-back. Raising it allows more returns before the jump. At least 1.")]
        [Min(1)] public int maxWithdraws = 2;
        [Tooltip("Position authority, in the navigator's weight units, when withdrawing or jumping out. Higher pushes harder away from the target. The sentence stores it negative. At least 0.5.")]
        [Min(0.5f)] public float escapeAuthority = 5f;
        [Tooltip("On, a withdraw-only ship stops taking withdraws once it has taken 'retreats' of them; a later break then stays in the current stance. Off, withdraw-only has no withdraw count. Withdraw-then-jump-out uses max withdraws instead.")]
        public bool commits;
        [Tooltip("Withdraws a committing withdraw-only ship may take before a later break stays put. 1 allows a single fall-back. Raising it allows more returns. At least 1.")]
        [Min(1)] public int retreats = 1;
        [Tooltip("Units from its target beyond which a ship in jump-out asks to leave the sector. Raising it makes the ship fly farther before the jump. At least 0.")]
        [Min(0f)] public float jumpsBeyond = 70f;

        [Header("Waves")]
        [Tooltip("On, a rival of this temper whose wave places it ahead of the player activates its keystone as it arrives, so a stealth rival starts hidden. A faction with no authored wave recipes also places its rival there. Off, the keystone waits for the fight, and a faction with no recipes sends its rival in on the front screen.")]
        public bool ambushes;
        [Tooltip("On, WaveDirector holds a minion of this temper that jumped out of the sector and sends it again with the next rival's wave. Off, a jumped minion stays gone.")]
        public bool regroupsWithoutLeader;

        private void OnValidate()
        {
            if (pressShieldBack <= pressShieldBelow)
                throw new InvalidOperationException(
                    $"{name}: press shield back must sit above press shield below, or a press starts and ends on the same shield");
            if (breakBehavior is not (BreakBehavior.WithdrawOnly or BreakBehavior.WithdrawThenJumpOut)) return;
            if (reengageAbove < breakBelow)
                throw new InvalidOperationException(
                    $"{name}: reengage above sits under break below, so break and return scores overlap");
            if (routBelow > breakBelow)
                throw new InvalidOperationException(
                    $"{name}: rout below sits above break below, so a rout is not a deeper break");
        }
    }
}
