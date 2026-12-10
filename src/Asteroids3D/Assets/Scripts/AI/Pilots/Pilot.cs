using System;
using AI;
using AI.Context;
using AI.Jobs;
using AI.Tactics;
using Combat.Targeting;
using Movement;
using Ships;
using Ships.Command;
using UnityEngine;
using AI.Strategy;

namespace AI.Pilots
{
    /// <summary>The one scripted opponent component: target validity, the 5 Hz recompute cache, missile evasion blended over the law, and the border tangent-steer. The matrix lane Configures a pinned target and flies <see cref="OpponentArchetype"/>; an authored pilot flies its temper and can track the context's enemy.
    /// With that enemy gone, a live-targeting pilot roams around its last live position (the wreck) through held waypoints. A concealed enemy is hunted by the last-seen search and, once that gives up, wandered from like a dead one with no circling; it is recalled the moment it shows, wherever it is. A lost enemy, still alive and not concealed, is circled for its laps and then recalled once. A dead one is circled only when the temper circles the wreck, then wanders, and otherwise wanders from the start.
    /// A pilot with tactics settings never reads <c>archetype</c>. <see cref="TacticRules"/> picks the tactic, and the ship flies that law through the same evasion and border pack. A temper whose navigator settings weight the squad ring flies attack, flank, stand-off, fall-back, ambush and mine runs as aim-only MPC; missile evasion, the border, roaming, break-off, jump-out and last stand stay on their laws. A ship that jumps out flees past the border. A minion whose leader is gone flies its wounded response, or regroups. An owner's route (<see cref="SteerTo"/>) overrides every job. A limping ship never uses its keystone.</summary>
    public sealed class Pilot : Brain
    {
        private const int RecomputeIntervalTicks = 10;
        internal const float ReactionDelay = 0.4f;
        // A missile in its slow start must not read as far away.
        private const float ClosingSpeedFloor = 15f;
        private const float UrgencyFarTime = 2f;
        private const float UrgencyNearTime = 0.5f;
        private const float EvadeKeystoneUrgency = 0.5f;
        private const float EvadeKeystoneAlignment = 30f;
        private const float RoamRingMin = 35f;
        private const float RoamRingMax = 60f;
        private const float RoamLaps = 2f;
        private const float RoamWanderRadius = 120f;

        [Tooltip("Track the context's enemy, resetting the pilot whenever it changes; off flies the Configure-pinned target.")]
        [SerializeField] private bool liveTargeting;

        [Tooltip("This pilot's temper: its home tactic and how it roams. A pilot with these settings never reads its archetype. Empty flies the archetype alone.")]
        [SerializeField] private Temper tactics;

        [Tooltip("Lean away from and fire the keystone clear of missiles tracking this ship. Off flies the archetype law alone. The Dummy never evades.")]
        [SerializeField] private bool evadeMissiles;

        // The matrix lane's Configure sets these; an authored pilot flies the defaults.
        private OpponentArchetype archetype = OpponentArchetype.Aggressor;
        private OpponentDraw shape = new()
        {
            speedFraction = 0.85f,
            jukePeriod = 1.2f,
            orbitDirection = 1,
            desiredRange = 10f,
        };
        private int jukeSeed = 1;
        private float borderRadius = 500f;

        private Ship target;
        private Ship droppedTarget;
        private Vector2 arenaCenter;
        private bool borderAnchored;

        // An owner's route overrides every job, guns cold.
        private Vector2? steerPoint;
        private float steerSpeed;

        private int tickCounter;
        private BrainDecision? cachedDecision;

        private System.Random rng;
        private int jukeSign = 1;
        private int recomputes;
        private int jukeEveryRecomputes = 1;

        private int threatSeenTick = -1;
        private ITrackingMissile evadedMissile;
        private int escapeSide;

        private int tacticTick;
        private int flankSign;
        private bool wounded;
        private bool leaderLost;
        private int? respondingTick;
        private int? mineDropTick;
        // Outlives every reset, so the next hiding still alternates the run's play.
        private readonly MineRun mineRun = new();
        // Outlives a live-target change: a ship that finds a new target keeps its spent retreats.
        private int retreatsTaken;

        // Outlives ResetState: the live-target change that resets the brain is when roaming begins.
        private Vector2? wreck;
        private Navigator navigator;

        private bool UsesSquadDmpc => navigator && navigator.mpcSettings && navigator.mpcSettings.wSquadRing > 0f;

        private bool roaming;
        private bool sawHiding;
        private bool roamCircling;
        private Vector2 roamCenter;
        private Vector2 roamWaypoint;
        private float roamAngle;
        private float roamDegrees;
        private int roamLane;
        private System.Random roamRng;

        internal Vector2 RoamCenter => roamCenter;
        internal Vector2 RoamWaypoint => roamWaypoint;
        internal bool RoamCircling => roamCircling;

        internal bool Wounded => wounded;
        internal float? RespondingSeconds => respondingTick.HasValue
            ? (tickCounter - respondingTick.Value) * Time.fixedDeltaTime
            : null;
        internal int RetreatsTaken => retreatsTaken;

        internal Temper AuthoredTemper => tactics;

        internal void ReplaceTemper(Temper replacement) => tactics = replacement;

        internal bool Steered => steerPoint.HasValue;

        // An owner's route flies blind, so it never sights the target.
        internal override bool SensesHeld => Steered;

        public void SteerTo(Vector2 planePoint, float speed)
        {
            steerPoint = planePoint;
            steerSpeed = speed;
        }

        public void ClearSteer() => steerPoint = null;

        public void Configure(Ship target, OpponentArchetype archetype, in OpponentDraw shape, int jukeSeed,
            Vector2 arenaCenter, float borderRadius)
        {
            this.target = target;
            this.archetype = archetype;
            this.shape = shape;
            this.jukeSeed = jukeSeed;
            this.arenaCenter = arenaCenter;
            this.borderRadius = borderRadius;
            borderAnchored = true;
            ResetFight();
        }

        public override void ResetState()
        {
            base.ResetState();
            ResetFight();
            steerPoint = null;
        }

        private void ResetFight()
        {
            ResetFlight();
            wounded = false;
            respondingTick = null;
            retreatsTaken = 0;
            leaderLost = false;
        }

        private void ResetFlight()
        {
            // A wound that never ends outlives a new target; its responding clock re-bases onto the reset tick count.
            var keepsWound = wounded && tactics && WoundedRules.NeverEnds(tactics);
            respondingTick = keepsWound && respondingTick.HasValue ? respondingTick - tickCounter : null;
            wounded = keepsWound;
            tickCounter = 0;
            cachedDecision = null;
            rng = new System.Random(jukeSeed);
            jukeSign = 1;
            recomputes = 0;
            jukeEveryRecomputes = Mathf.Max(1, Mathf.RoundToInt(
                shape.jukePeriod / (RecomputeIntervalTicks * Time.fixedDeltaTime)));
            threatSeenTick = -1;
            evadedMissile = null;
            roaming = false;
            sawHiding = false;
            CurrentTactic = null;
            mineDropTick = null;
        }

        public override BrainDecision? Decide(AIContext ctx)
        {
            if (ctx?.Self == null) return null;
            if (steerPoint.HasValue) return FlyTo.Fly(ctx.Self.Kinematics.pos, steerPoint.Value, steerSpeed);

            return Choose(ctx);
        }

        private BrainDecision? Choose(AIContext ctx)
        {
            // A destroyed leader compares equal to null; the assigned reference is what counts.
            if (!ReferenceEquals(ctx.Leader, null) && IsGone(ctx.Leader))
                leaderLost = true;

            if (!borderAnchored)
            {
                // No Configure call on authored pilots: the border centers at first Decide, target or not.
                arenaCenter = ctx.Self.Kinematics.pos;
                borderAnchored = true;
            }

            if (liveTargeting && ctx.Senses.Target != target)
            {
                droppedTarget = target;
                target = ctx.Senses.Target;
                ResetFlight();
            }

            if (liveTargeting && !IsGone(target)) wreck = target.Kinematics.pos;

            // A minion leaving after its leader died keeps leaving with its target out of sight.
            if (IsGone(target) && LeavesWithoutLeader() && wreck.HasValue)
                return Leave(ctx.Self, wreck.Value);

            // Null on a concealed target hands it to the last-seen search until the search gives up.
            if (archetype != OpponentArchetype.Dummy && IsGone(target))
            {
                var shown = sawHiding && LostTarget();
                sawHiding = IsConcealed(droppedTarget);
                return liveTargeting && (roaming || SearchSpent || !sawHiding) ? Roam(ctx.Self, shown) : null;
            }

            if (tickCounter % RecomputeIntervalTicks == 0)
                cachedDecision = BuildDecision(ctx);
            tickCounter++;
            return cachedDecision;
        }

        private bool LeavesWithoutLeader() => leaderLost && tactics
            && (tactics.regroupsWithoutLeader || tactics.wounded == WoundedResponse.JumpOut);

        private BrainDecision Leave(IShipStatus status, Vector2 from)
        {
            var self = status.Kinematics;
            CurrentTactic = Tactic.BreakOff;
            var flee = FleeVelocity(self.pos, from, shape.speedFraction * status.Dynamics.maxSpeed);
            return new BrainDecision(NavObjective.Planar(flee),
                jump: Vector2.Distance(self.pos, from) > tactics.jumpsBeyond);
        }

        private static bool IsGone(Ship ship) => !ship || !ship.gameObject.activeInHierarchy;

        private static bool IsConcealed(Ship ship) => !IsGone(ship) && ship.Lock.IsConcealed;

        private bool LostTarget() => !IsGone(droppedTarget) && !droppedTarget.Lock.IsConcealed;

        // A hidden enemy that shows is taken back wherever it is.
        private BrainDecision Roam(IShipStatus status, bool recallShown)
        {
            var self = status.Kinematics;
            var recall = recallShown;
            if (!roaming) recall |= BeginRoam(self.pos, self.vel);
            else if (Vector2.Distance(self.pos, roamWaypoint) <= ArchetypeRoam.ArrivalRadius)
                recall |= PickRoamWaypoint();

            var seek = ArchetypeRoam.SeekVelocity(self.pos, roamWaypoint,
                shape.speedFraction * status.Dynamics.maxSpeed);
            return new BrainDecision(NavObjective.Planar(ArchetypeSteering.BorderTangentSteer(self.pos, seek,
                arenaCenter, borderRadius, ArchetypeSteering.BorderMargin)), recall: recall);
        }

        private bool BeginRoam(Vector2 pos, Vector2 vel)
        {
            roaming = true;
            roamCenter = wreck ?? pos;
            roamCircling = !IsConcealed(droppedTarget) && (tactics.circlesWreck || LostTarget());
            var radial = pos - roamCenter;
            roamLane = radial.x * vel.y - radial.y * vel.x >= 0f ? 1 : -1;
            roamAngle = Mathf.Atan2(radial.y, radial.x) * Mathf.Rad2Deg;
            roamDegrees = 0f;
            // Pilots authored with the same jukeSeed must still pick their own waypoints.
            roamRng = new System.Random(unchecked(jukeSeed * 397) ^ GetInstanceID());
            return PickRoamWaypoint();
        }

        private bool PickRoamWaypoint()
        {
            if (roamCircling && roamDegrees >= RoamLaps * 360f)
            {
                roamCircling = false;
                if (LostTarget()) return true;
            }

            if (!roamCircling)
            {
                roamWaypoint = ArchetypeRoam.WanderWaypoint(roamCenter, RoamWanderRadius, roamRng);
                return false;
            }

            roamWaypoint = ArchetypeRoam.RingWaypoint(roamCenter, ref roamAngle, roamLane, RoamRingMin, RoamRingMax,
                roamRng, out var step);
            roamDegrees += step;
            return false;
        }

        private BrainDecision BuildDecision(AIContext ctx)
        {
            if (archetype == OpponentArchetype.Dummy)
                return new BrainDecision(NavObjective.Planar(Vector2.zero));

            var self = ctx.Self.Kinematics;
            var maxSpeed = ctx.Self.Dynamics.maxSpeed;
            if (tactics) return FlyTactic(ctx, in self, maxSpeed);

            switch (archetype)
            {
                case OpponentArchetype.Aggressor:
                    return Reflexes(ctx.Self, AttackRun.Fly(target.Id, self, target.Kinematics,
                        ctx.HoldRange ?? shape.desiredRange, 0f, shape.speedFraction * maxSpeed), keepBorder: true);
                default:
                    throw new ArgumentOutOfRangeException(nameof(archetype), archetype, null);
            }
        }

        private BrainDecision FlyTactic(AIContext ctx, in Kinematics self, float maxSpeed)
        {
            if (leaderLost && tactics.regroupsWithoutLeader)
            {
                CurrentTactic = Tactic.BreakOff;
                return Reflexes(ctx.Self, BreakOff.Fly(target.Id, self, target.Kinematics, NextJuke(),
                    shape.speedFraction * maxSpeed, leaves: true, tactics.jumpsBeyond), keepBorder: false);
            }

            var situation = Situation.Read(ctx, tactics);
            var speed = tactics.chasesFlatOut && !situation.inMyRange ? maxSpeed : shape.speedFraction * maxSpeed;
            var laneClear = situation.alliesInLane == 0;

            var respondingSeconds = RespondingSeconds ?? 0f;
            wounded = leaderLost || WoundedRules.Next(wounded, respondingSeconds, in situation, tactics, retreatsTaken);
            if (!wounded)
                respondingTick = null;

            var held = CurrentTactic.HasValue ? (tickCounter - tacticTick) * Time.fixedDeltaTime : float.PositiveInfinity;
            if (!situation.mineLive) mineDropTick = null;
            else mineDropTick ??= tickCounter;
            var sinceDrop = mineDropTick.HasValue
                ? (tickCounter - mineDropTick.Value) * Time.fixedDeltaTime
                : float.PositiveInfinity;
            var tactic = TacticRules.Next(CurrentTactic ?? tactics.home, held, in situation, tactics, wounded, sinceDrop);
            // An ambush holds for its strike, so its clock starts when the ship shows.
            if (tactic != CurrentTactic || (tactic == Tactic.Ambush && situation.selfConcealed))
                tacticTick = tickCounter;
            CurrentTactic = tactic;

            if (wounded && respondingTick == null && WoundedRules.InEffect(tactics, tactic))
            {
                respondingTick = tickCounter;
                retreatsTaken++;
            }

            var them = target.Kinematics;
            if (situation.openSide != Vector2.zero)
                flankSign = Vector2.Dot(Vector2.Perpendicular(them.pos - self.pos), situation.openSide) >= 0f ? 1 : -1;
            var gunRange = ctx.HoldRange ?? shape.desiredRange;
            var flankSide = flankSign != 0 ? flankSign : (shape.orbitDirection >= 0 ? 1 : -1);
            var id = target.Id;
            var useSquad = UsesSquadDmpc
                && tactic is Tactic.AttackRun or Tactic.Flank or Tactic.StandOff or Tactic.FallBack
                    or Tactic.Ambush or Tactic.MineRun;
            var flown = useSquad
                ? new BrainDecision(
                    NavObjective.Anchored(id).Facing(0f, FreeNose(ctx) ? 0f : 1f),
                    engagePrimary: true, engageSecondary: true)
                : tactic switch
            {
                Tactic.AttackRun => AttackRun.Fly(id, self, them, gunRange, tactics.attackRunMargin, speed),
                Tactic.Flank => Flank.Fly(id, self, them, gunRange, flankSide, shape.speedFraction, maxSpeed,
                    laneClear),
                Tactic.StandOff => StandOff.Fly(id, self, them, situation.targetRange, tactics.standOffMargin, speed,
                    situation.inTargetsCone, laneClear),
                Tactic.BreakOff => BreakOff.Fly(id, self, them, NextJuke(), speed,
                    leaves: wounded && tactics.wounded == WoundedResponse.JumpOut, tactics.jumpsBeyond),
                Tactic.FallBack => FallBack.Fly(id, self, them, situation.myRange, tactics.fallBackMargin,
                    gunRange + tactics.attackRunMargin, speed, laneClear),
                Tactic.Charge => Charge.Fly(id, self, them, tactics.chargeRange, speed),
                Tactic.Ambush => Ambush.Fly(id, self, them, tactics.ambushAhead, gunRange, speed,
                    situation.selfConcealed, situation.kitReady),
                Tactic.MineRun => mineRun.Fly(id, self, them, in situation, tactics, speed, flankSide),
                _ => throw new ArgumentOutOfRangeException(nameof(tactic), tactic, null),
            };
            // A ship that jumps out flees past the border.
            return Reflexes(ctx.Self, flown,
                keepBorder: tactic != Tactic.BreakOff || tactics.wounded != WoundedResponse.JumpOut);
        }

        private int NextJuke()
        {
            if (recomputes++ % jukeEveryRecomputes == 0)
                jukeSign = rng.Next(2) == 0 ? -1 : 1;
            return jukeSign;
        }

        private Vector2 FleeVelocity(Vector2 selfPos, Vector2 threatPos, float speed) =>
            ArchetypeLaws.FleeVelocity(selfPos, threatPos, NextJuke(), speed);

        /// <summary>The pilot's reflexes over whatever job it flies. Missile evasion blends a planar velocity toward the escape and weakens the nose, then the border steer bends the velocity. An aim-only squad job gains a planar velocity only while it is evading or against the border.</summary>
        private BrainDecision Reflexes(IShipStatus status, in BrainDecision job, bool keepBorder)
        {
            var self = status.Kinematics;
            var urgency = Evade(status, out var escapeHeading);
            var hold = 1f - urgency;
            var nav = job.nav;
            var aim = nav.sentence.aim;
            NavObjective flown;
            if (!nav.hasPlanarVelocity && nav.TryGetAnchorId(out var squadAnchor))
            {
                var nearBorder = keepBorder
                    && Vector2.Distance(self.pos, arenaCenter) > borderRadius - ArchetypeSteering.BorderMargin;
                if (urgency > 0.05f || nearBorder)
                {
                    var velocity = urgency > 0.05f
                        ? ArchetypeLaws.EvasionVelocity(self.vel, escapeHeading, status.Dynamics.maxSpeed, urgency)
                        : self.vel;
                    var worldVelocity = keepBorder
                        ? ArchetypeSteering.BorderTangentSteer(self.pos, velocity, arenaCenter, borderRadius,
                            ArchetypeSteering.BorderMargin)
                        : velocity;
                    var steer = NavObjective.Anchored(squadAnchor).Planar(worldVelocity);
                    flown = aim.armed ? steer.Facing(aim.offsetRad, aim.weight * hold) : steer;
                }
                else
                {
                    var holdNav = NavObjective.Anchored(squadAnchor);
                    flown = aim.armed ? holdNav.Facing(aim.offsetRad, aim.weight * hold) : holdNav;
                }
            }
            else
            {
                if (!nav.hasPlanarVelocity)
                    throw new InvalidOperationException("A pilot's reflexes bend a planar job or an aim-only squad job; this job is neither.");
                var velocity = ArchetypeLaws.EvasionVelocity(nav.planarVelocity, escapeHeading,
                    status.Dynamics.maxSpeed, urgency);
                var worldVelocity = keepBorder
                    ? ArchetypeSteering.BorderTangentSteer(self.pos, velocity, arenaCenter, borderRadius,
                        ArchetypeSteering.BorderMargin)
                    : velocity;
                if (nav.TryGetAnchorId(out var anchor))
                {
                    var steer = NavObjective.Anchored(anchor).Planar(worldVelocity);
                    flown = aim.armed ? steer.Facing(aim.offsetRad, aim.weight * hold) : steer;
                }
                else
                    flown = NavObjective.Planar(worldVelocity);
            }

            var evade = urgency > 0f && urgency >= EvadeKeystoneUrgency
                && Vector2.Angle(self.Forward, escapeHeading) <= EvadeKeystoneAlignment;
            return new BrainDecision(flown, job.engagePrimary, job.engageSecondary, evade ? KeystoneUse.Press : job.keystone, job.jump,
                job.recall);
        }

        private float Evade(IShipStatus status, out Vector2 escapeHeading)
        {
            escapeHeading = Vector2.zero;
            var trackers = status.TrackingMissiles;
            if (!evadeMissiles || trackers.Count == 0)
            {
                threatSeenTick = -1;
                evadedMissile = null;
                return 0f;
            }

            if (threatSeenTick < 0) threatSeenTick = tickCounter;
            if ((tickCounter - threatSeenTick) * Time.fixedDeltaTime < ReactionDelay) return 0f;

            var self = status.Kinematics;
            var missile = ArchetypeLaws.MostUrgentTracker(in self, trackers, ClosingSpeedFloor, out var timeToImpact);
            var missilePos = missile.Kinematics.pos;
            if (missile != evadedMissile)
            {
                evadedMissile = missile;
                escapeSide = ArchetypeLaws.EscapeSide(in self, missilePos);
            }

            escapeHeading = ArchetypeLaws.EscapeHeading(self.pos, missilePos, escapeSide);
            return ArchetypeLaws.EvasionUrgency(timeToImpact, UrgencyFarTime, UrgencyNearTime);
        }

        // A gunless rear-drop mine layer has nothing to point at, so it flies nose-first along its trail.
        private static bool FreeNose(AIContext ctx)
        {
            var weapons = ctx.Scout.Weapons;
            if (weapons == null || weapons.AimSlot != WeaponSlot.Secondary) return false;
            var ordnance = weapons.Mount(WeaponSlot.Secondary);
            return ordnance && ordnance.DropsBehindShip;
        }

        // Awake, not OnValidate: the base pilot prefab has no temper, so variants inherit none.
        private void Awake()
        {
            navigator = GetComponent<Navigator>();
            if (!liveTargeting) return;
            if (!tactics)
                throw new InvalidOperationException($"{name}: a live-targeting pilot must name its temper");
            if (!searchSettings)
                throw new InvalidOperationException($"{name}: a live-targeting pilot must name its search settings");
        }
    }
}
