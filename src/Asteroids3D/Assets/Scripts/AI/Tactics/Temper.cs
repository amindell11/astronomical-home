using System;
using UnityEngine;

namespace AI.Tactics
{
    /// <summary>An authored pilot's policy. Squad-ring pilots use its outlook weights and stance
    /// thresholds alongside its lockout rush settings. Other pilots use its tactic and wounded-response settings.</summary>
    [CreateAssetMenu(fileName = "Temper", menuName = "AI/Temper")]
    public class Temper : ScriptableObject
    {
        [Header("Situation")]
        [Tooltip("Full width, in degrees, of the cone off the target's nose. A ship inside it and inside the " +
                 "target's primary gun range is exposed, and a side of the target inside it is never open.")]
        [Range(0f, 360f)] public float exposureCone = 60f;
        [Tooltip("Width, in units, of a ship's firing lane to its target. An ally whose centre sits inside it, " +
                 "between the ship and the target, is in the lane.")]
        [Min(0f)] public float laneWidth = 4f;

        [Header("Tactics")]
        [Tooltip("The tactic the ship flies when no rule overrides it.")]
        public Tactic home = Tactic.AttackRun;
        [Tooltip("Units beyond its gun hold range at which the ship flies its attack run (0 = at the hold range).")]
        [Min(0f)] public float attackRunMargin;
        [Tooltip("With the target beyond its primary gun range, flies at full speed instead of its cruising fraction.")]
        public bool chasesFlatOut;
        [Tooltip("With a dead target, circle the wreck for a few laps before wandering. Off, a dead target wanders from the start. A lost target is circled either way.")]
        public bool circlesWreck = true;
        [Tooltip("Seconds since the ship was last hit within which a gauge under its breaking point makes it hurt.")]
        [Min(0f)] public float hitWithin = 2f;
        [Tooltip("Shield %, below which a ship in the target's guns flanks or stands off instead of pressing. " +
                 "At 0 it always presses; at 100 it never flies into the guns, even with a full shield.")]
        [Range(0f, 100f)] public float nerveShield = 50f;
        [Tooltip("Units outside the target's primary gun range at which a ship standing off waits.")]
        [Min(0f)] public float standOffMargin = 5f;
        [Tooltip("Seconds a ship holds its tactic or stance before a normal transition. Longer makes decisions more persistent; a rout or critical hull can interrupt a stance hold. Range 0 or more.")]
        [Min(0f)] public float minimumHold = 2f;
        [Tooltip("With its leader dead, a pilot that is not flying the squad ring leaves the sector past 'jumps beyond', guns cold, instead of its wounded response. When this minion jumps out of the sector, WaveDirector holds it to rejoin the next rival's wave.")]
        public bool regroupsWithoutLeader;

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

        [Header("Circle Cut")]
        [Tooltip("When on, a squad pilot can cut across the path of a target that keeps circling. Off disables the manoeuvre for this pilot.")]
        public bool cutsCircles = true;
        [Tooltip("Degrees the target must sweep in one direction before a pilot can cut. From 0 degrees upward. Raise it to let the target circle longer before the pilot reacts.")]
        [Min(0f)] public float cutAfterDegrees = 120f;
        [Tooltip("Seconds the pilot crawls along the chosen heading before dashing. From 0 seconds upward. Raise it to give the target more time to read the wind-up.")]
        [Min(0f)] public float cutWindup = 0.6f;
        [Tooltip("Units beyond the chosen point the pilot tries to dash before recovering. From 0 units upward. Raise it to carry the dash farther past the point.")]
        [Min(0f)] public float cutOvershoot = 8f;
        [Tooltip("Seconds the pilot coasts with guns cold after the dash. From 0 seconds upward. Raise it to give the target more time to punish a miss.")]
        [Min(0f)] public float cutRecover = 1.5f;
        [Tooltip("Seconds from the start of a cut before this pilot or a squadmate in sight can start another. From 0 seconds upward. Raise it to space out cuts.")]
        [Min(0f)] public float cutCooldown = 9f;

        [Header("Lockout Rush")]
        [Tooltip("On lets the pilot warn and close in when its target's primary overheats. Off keeps the normal engagement ring.")]
        public bool rushesLockout;
        [Tooltip("Seconds the engine flare warns before the pilot closes on an overheated target, rounded up to the next 0.2 second decision. At least 0.3. Higher values give the target longer to break away.")]
        [Min(0.3f)] public float rushReaction = 0.5f;
        [Tooltip("Maximum seconds the pilot flies the tighter ring while its target's primary is overheated. At least 0.2 seconds. Higher values sustain the rush longer if the target stays overheated.")]
        [Min(0.2f)] public float rushMaxSeconds = 3f;

        [Header("Ambush")]
        [Tooltip("Each time its keystone is ready it fires it, flies hidden with guns cold to a point ahead of the target's nose, and fires once it shows. With an ion mine mounted and ready, it spends that hiding on a mine run instead. Off, a mine carrier flies the same pass in the open, then away from its mine.")]
        public bool ambushes;
        [Tooltip("Units ahead of the target's nose the ship flies to while hidden.")]
        [Min(0f)] public float ambushAhead = 15f;
        [Tooltip("Seconds the ambush holds after the ship shows: its strike, guns hot.")]
        [Min(0f)] public float ambushHold = 4f;

        [Header("Mines")]
        [Tooltip("Units: drops the mine once the target is this close behind it.")]
        [Min(0f)] public float dropBehind = 6f;
        [Tooltip("Units past the target the ship aims for while hidden, so it passes over them.")]
        [Min(0f)] public float passBeyond = 6f;
        [Tooltip("Seconds the run holds after the drop, flying away so a chaser crosses the mine.")]
        [Min(0f)] public float mineHold = 3f;

        [Header("When hurt")]
        [Tooltip("What a hurt ship does. Break off stops firing. Fall back keeps firing. Turn cautious stays out of the target's guns. Last stand closes to point-blank and presses, firing, until it dies. Jump out flies straight away and leaves the sector past a distance. Never ignores the wound.")]
        public WoundedResponse wounded = WoundedResponse.BreakOff;
        [Tooltip("Shield or hull, the gauge a ship reads to decide it is hurt.")]
        public WoundGauge woundedBy = WoundGauge.Shield;
        [Tooltip("Gauge %, below which a ship hit within the last 'hit within' seconds is hurt.")]
        [Range(0f, 100f)] public float woundedBelow = 25f;
        [Tooltip("What ends being hurt: the shield coming back, or a fixed number of seconds. A last stand or a jump out never ends.")]
        public WoundedEnds woundedEnds = WoundedEnds.WhenShieldIsBack;
        [Tooltip("Shield %, at or above which a ship is no longer hurt, when the shield coming back ends it.")]
        [Range(0f, 100f)] public float shieldBack = 80f;
        [Tooltip("Seconds a ship flies its response before it stops being hurt, when seconds end it.")]
        [Min(0f)] public float woundedSeconds = 5f;
        [Tooltip("After its retreats the ship is never hurt again. Off means no limit.")]
        public bool commits;
        [Tooltip("Retreats a committing ship takes before it is never hurt again.")]
        [Min(1)] public int retreats = 1;
        [Tooltip("Units inside its own primary gun range at which a ship falling back holds.")]
        [Min(0f)] public float fallBackMargin = 1f;
        [Tooltip("Units from its target at which a ship making its last stand holds and fires.")]
        [Min(0f)] public float chargeRange = 6f;
        [Tooltip("Units from its target beyond which a ship that jumps out, or regroups, leaves the sector.")]
        [Min(0f)] public float jumpsBeyond = 70f;

        private void OnValidate()
        {
            if (home == Tactic.BreakOff)
                throw new InvalidOperationException($"{name}: a ship cannot make breaking off its home tactic");
            if (home == Tactic.Charge)
                throw new InvalidOperationException($"{name}: a ship cannot make its last stand its home tactic");
            if (home == Tactic.Ambush)
                throw new InvalidOperationException($"{name}: a ship cannot make ambushing its home tactic");
            if (home == Tactic.MineRun)
                throw new InvalidOperationException($"{name}: a ship cannot make its mine run its home tactic");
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
