using System;
using AI;
using AI.Context;
using AI.Jobs;
using AI.Tactics;
using Combat.Targeting;
using Combat.Weapons;
using Movement;
using Ships;
using Ships.Command;
using UnityEngine;
using AI.Navigation.MPC;
using AI.Strategy;

namespace AI.Pilots
{
    /// <summary>Scripted opponent decisions, recomputed at 5 Hz. The matrix lane flies a pinned target;
    /// an authored pilot follows its temper and can track the target from its context.
    /// On losing a target, it searches or roams around the last live position until recall.
    /// With the squad ring enabled, <see cref="FightOutlook"/> and <see cref="StanceRules"/> govern the fight.
    /// Squad pilots hold a fixed course through a circle cut until they recover or the stance breaks.
    /// <see cref="SquadMod"/> scales the engagement ring for stances and lockout rushes.
    /// Without the ring, <see cref="TacticRules"/> and <see cref="WoundedRules"/> choose the flight law.
    /// Missile evasion and border steering wrap both paths, except that jump-out may cross the border.
    /// An owner's route (<see cref="SteerTo"/>) overrides every job.</summary>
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
        private const float RoamLaps = 2f;
        private const float LockoutRushRange = 50f;

        [Tooltip("Track the context's enemy, resetting the pilot whenever it changes; off flies the Configure-pinned target.")]
        [SerializeField] private bool liveTargeting;

        [Tooltip("This pilot's temper: its home tactic and how it roams. With a squad ring, selects stances instead of the authored tactics. Empty flies the archetype alone.")]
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

        private bool UsesSquadDmpc => navigator && navigator.mpcSettings.wSquadRing > 0f;

        private StanceMemory stanceMemory;
        private bool stanceInitialized;
        private readonly CircleRead circleRead = new();
        private readonly CircleCut circleCut = new();
        private (WeaponComponent gun, int cycle)? answeredLockout;
        private int rushTellTick;

        internal bool LockoutRushCommitted { get; private set; }

        internal FightOutlook LastOutlook { get; private set; }
        internal StanceMemory StanceState => stanceMemory;
        internal bool UsesOutlookTactics => UsesSquadDmpc && tactics;
        internal bool CuttingCircle => circleCut.Active;
        public override Posture? CommittedPosture =>
            circleCut.CommittedPosture ?? (LockoutRushCommitted ? Posture.Committing : null);

        private bool roaming;
        private bool sawHiding;
        private float roamAngle;
        private float roamDegrees;
        private int roamLane;
        private System.Random roamRng;

        internal Vector2 RoamCenter { get; private set; }
        internal Vector2 RoamWaypoint { get; private set; }
        internal bool RoamCircling { get; private set; }

        internal bool Wounded => wounded;
        internal float? RespondingSeconds => respondingTick.HasValue
            ? (tickCounter - respondingTick.Value) * Time.fixedDeltaTime
            : null;
        internal int RetreatsTaken => retreatsTaken;

        internal Temper AuthoredTemper => tactics;

        internal bool LiveTargeting => liveTargeting;

        internal void ReplaceTemper(Temper replacement) => tactics = replacement;

        internal bool Steered => steerPoint.HasValue;

        // An owner's route flies blind, so it never sights the target.
        internal override bool SensesHeld => Steered;

        public void SteerTo(Vector2 planePoint, float speed)
        {
            if (circleCut.Active)
            {
                circleCut.Cancel();
                cachedDecision = null;
            }
            circleRead.Reset();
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
            ResetFight();
            base.ResetState();
            steerPoint = null;
        }

        private void ResetFight()
        {
            circleCut.Reset();
            stanceMemory = default;
            stanceInitialized = false;
            LastOutlook = default;
            answeredLockout = null;
            ResetFlight();
            wounded = false;
            respondingTick = null;
            retreatsTaken = 0;
            leaderLost = false;
            SetStance(TacticalStance.Engage);
        }

        private void ResetFlight()
        {
            // A wound that never ends outlives a new target; its responding clock re-bases onto the reset tick count.
            var keepsWound = wounded && tactics && WoundedRules.NeverEnds(tactics);
            respondingTick = keepsWound && respondingTick.HasValue ? respondingTick - tickCounter : null;
            wounded = keepsWound;
            circleRead.Reset();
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
            EndLockoutRush();
            if (!stanceInitialized) return;
            if (stanceMemory.stance is not (TacticalStance.JumpOut or TacticalStance.LastStand))
            {
                stanceMemory.stance = TacticalStance.Engage;
                stanceMemory.stanceSeconds = tactics ? tactics.minimumHold : 0f;
            }
            SetStance(stanceMemory.stance);
        }

        public override BrainDecision? Decide(AIContext ctx)
        {
            if (steerPoint.HasValue)
            {
                EndLockoutRush();
                return new BrainDecision(NavObjective.Planar(
                    ArchetypeRoam.SeekVelocity(ctx.Self.Kinematics.pos, steerPoint.Value, steerSpeed)));
            }

            if (ctx.LeaderState == LeaderState.Lost)
                leaderLost = true;

            if (!borderAnchored)
            {
                // No Configure call on authored pilots: the border centers at first Decide, target or not.
                arenaCenter = ctx.Self.Kinematics.pos;
                borderAnchored = true;
            }

            if (liveTargeting && ctx.Senses.Target != target)
            {
                target = ctx.Senses.Target;
                ResetFlight();
            }

            var targetGone = IsGone(target);
            if (!targetGone)
            {
                var motion = target.Kinematics;
                if (liveTargeting) wreck = motion.pos;
                if (UsesOutlookTactics && tactics.cutsCircles)
                    circleRead.Observe(motion.pos, motion.vel, Time.fixedDeltaTime);
            }

            if (targetGone && circleCut.Active)
            {
                if (cachedDecision == null || tickCounter % RecomputeIntervalTicks == 0)
                    cachedDecision = ContinueCircleCut(ctx.Self, Time.fixedTimeAsDouble);
                tickCounter++;
                if (cachedDecision.HasValue) return cachedDecision;
            }

            // A jump-out must survive losing its target.
            if (targetGone && (UsesSquadDmpc ? CurrentStance == TacticalStance.JumpOut : LeavesWithoutLeader())
                && wreck.HasValue)
                return Leave(ctx.Self, wreck.Value);

            // Null hands a concealed target to the last-seen search until the search gives up.
            if (archetype != OpponentArchetype.Dummy && targetGone)
            {
                EndLockoutRush();
                var shown = sawHiding && Shows(ctx.Senses.Lost);
                sawHiding = IsConcealed(ctx.Senses.Lost);
                return liveTargeting && (SearchSpent || Search is not { Active: true }) ? Roam(ctx, shown) : null;
            }

            if (cachedDecision == null || tickCounter % RecomputeIntervalTicks == 0)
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
            var flee = ArchetypeLaws.FleeVelocity(self.pos, from, NextJuke(), shape.speedFraction * status.Dynamics.maxSpeed);
            return new BrainDecision(NavObjective.Planar(flee),
                jump: Vector2.Distance(self.pos, from) > tactics.jumpsBeyond);
        }

        private static bool IsGone(Ship ship) => !ship || !ship.gameObject.activeInHierarchy;

        private static bool IsConcealed(Ship ship) => !IsGone(ship) && ship.Lock.IsConcealed;

        private static bool Shows(Ship ship) => !IsGone(ship) && !ship.Lock.IsConcealed;

        // A hidden enemy that shows is taken back wherever it is.
        private BrainDecision Roam(AIContext ctx, bool recall)
        {
            var status = ctx.Self;
            var lost = ctx.Senses.Lost;
            var self = status.Kinematics;
            if (!roaming) recall |= BeginRoam(lost, self.pos, self.vel);
            else if (Vector2.Distance(self.pos, RoamWaypoint) <= ArchetypeRoam.ArrivalRadius)
                recall |= PickRoamWaypoint(lost);

            var seek = ArchetypeRoam.SeekVelocity(self.pos, RoamWaypoint,
                shape.speedFraction * status.Dynamics.maxSpeed);
            return new BrainDecision(NavObjective.Planar(ArchetypeSteering.BorderTangentSteer(self.pos, seek,
                arenaCenter, borderRadius)), recall: recall);
        }

        private bool BeginRoam(Ship lost, Vector2 pos, Vector2 vel)
        {
            roaming = true;
            RoamCenter = wreck ?? pos;
            RoamCircling = !IsConcealed(lost) && (tactics.circlesWreck || Shows(lost));
            var radial = pos - RoamCenter;
            roamLane = radial.x * vel.y - radial.y * vel.x >= 0f ? 1 : -1;
            roamAngle = Mathf.Atan2(radial.y, radial.x) * Mathf.Rad2Deg;
            roamDegrees = 0f;
            // Pilots authored with the same jukeSeed must still pick their own waypoints.
            roamRng = new System.Random(unchecked(jukeSeed * 397) ^ GetInstanceID());
            return PickRoamWaypoint(lost);
        }

        private bool PickRoamWaypoint(Ship lost)
        {
            if (RoamCircling && roamDegrees >= RoamLaps * 360f)
            {
                RoamCircling = false;
                if (Shows(lost)) return true;
            }

            if (!RoamCircling)
            {
                RoamWaypoint = ArchetypeRoam.WanderWaypoint(RoamCenter, roamRng);
                return false;
            }

            RoamWaypoint = ArchetypeRoam.RingWaypoint(RoamCenter, ref roamAngle, roamLane, roamRng, out var step);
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

            return Reflexes(ctx.Self, AttackRun.Fly(target.Id, self, target.Kinematics,
                ctx.HoldRange ?? shape.desiredRange, 0f, shape.speedFraction * maxSpeed), keepBorder: true);
        }

        private BrainDecision FlyTactic(AIContext ctx, in Kinematics self, float maxSpeed)
        {
            if (UsesSquadDmpc) return FlySquadStance(ctx, in self);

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
            var flown = tactic switch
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

        private BrainDecision FlySquadStance(AIContext ctx, in Kinematics self)
        {
            var situation = Situation.Read(ctx, tactics);
            var outlook = FightOutlook.Evaluate(in situation, tactics);
            LastOutlook = outlook;
            var dt = 0f;
            if (!stanceInitialized)
            {
                stanceMemory = StanceMemory.Initial(tactics.minimumHold);
                stanceInitialized = true;
            }
            else
                dt = RecomputeIntervalTicks * Time.fixedDeltaTime;

            stanceMemory = StanceRules.Next(in stanceMemory, in outlook, tactics, dt);
            var stance = stanceMemory.stance;
            var rush = !circleCut.Active && UpdateLockoutRush(ctx, in situation, stance);
            var breaksOff = stance is TacticalStance.Withdraw or TacticalStance.JumpOut;
            var canCut = stance is TacticalStance.Engage or TacticalStance.Press;
            if (!canCut) circleCut.Cancel();
            var runsMine = situation.laysMines && !situation.targetStalled && (situation.mineReady || situation.mineLive);
            CurrentTactic = breaksOff ? Tactic.BreakOff
                : stance == TacticalStance.LastStand ? Tactic.Charge
                : runsMine && !rush ? Tactic.MineRun
                : Tactic.AttackRun;
            SetStance(stance);

            if (canCut)
            {
                var now = Time.fixedTimeAsDouble;
                if (!circleCut.Active) TryStartCircleCut(ctx, self.pos, now);
                if (circleCut.Active && ContinueCircleCut(ctx.Self, now) is { } cut) return cut;
            }
            var nav = NavObjective.Anchored(target.Id).Squad(rush ? SquadMod.Rush : stance switch
            {
                TacticalStance.Press => SquadMod.Press,
                TacticalStance.LastStand => SquadMod.LastStand,
                TacticalStance.Withdraw => SquadMod.Withdraw,
                TacticalStance.JumpOut => SquadMod.JumpOut,
                _ => default,
            });
            var flown = breaksOff
                ? new BrainDecision(nav.Position(0f, 0f, 0f, -tactics.escapeAuthority).Facing(0f, 0f), keystone: KeystoneUse.Hold,
                    jump: stance == TacticalStance.JumpOut
                        && Vector2.Distance(self.pos, target.Kinematics.pos) > tactics.jumpsBeyond)
                : new BrainDecision(nav.Facing(0f, FreeNose(ctx) ? 0f : 1f), engagePrimary: true, engageSecondary: true);
            return Reflexes(ctx.Self, flown, keepBorder: stance != TacticalStance.JumpOut);
        }

        private BrainDecision? ContinueCircleCut(IShipStatus self, double now)
        {
            circleCut.Advance(self.Kinematics, tactics, now);
            return circleCut.Active ? Reflexes(self, circleCut.Fly(), keepBorder: true) : null;
        }

        private bool CanStartCircleCut(AIContext ctx, double now)
        {
            if (!UsesOutlookTactics || !tactics.cutsCircles || Steered || archetype == OpponentArchetype.Dummy
                || !circleRead.HasCircle || circleRead.HeldDegrees < tactics.cutAfterDegrees
                || CurrentStance is not (TacticalStance.Engage or TacticalStance.Press)
                || LockoutRushCommitted || ctx.Self is LimpingShip { Limping: true } || circleCut.BlocksStart(now, tactics.cutCooldown))
                return false;
            // A cloaked ship shows no wind-up, and a ram is already committed.
            var me = Situation.Myself(ctx);
            return !me.Lock.IsConcealed && !(me.Keystone && me.Keystone.SeeksContact);
        }

        private void TryStartCircleCut(AIContext ctx, Vector2 from, double now)
        {
            var maxSpeed = ctx.Self.Dynamics.maxSpeed;
            if (!CanStartCircleCut(ctx, now)
                || !CircleCut.TryPickPoint(circleRead, from, maxSpeed, tactics, out var point))
                return;

            if (ctx.Scout.ShipScan is { } scan)
            {
                var registry = ctx.Scout.Registry;
                var self = ctx.Self.Id;
                var sightSq = ctx.Scout.sightRange * ctx.Scout.sightRange;
                var distanceSq = (point - from).sqrMagnitude;
                for (var i = 0; i < scan.count; i++)
                {
                    var id = scan.shipIds[i];
                    if (id == self || !registry.IsFriendly(self, id)
                        || !registry.TryGetShip(id, out var ally) || IsGone(ally)
                        || (ally.Kinematics.pos - from).sqrMagnitude > sightSq)
                        continue;
                    var flight = ally.Flight as AIFlight;
                    var mate = flight ? flight.Brain as Pilot : null;
                    if (!mate) continue;

                    if (mate.circleCut.BlocksStart(now, tactics.cutCooldown)) return;

                    var allyPos = ally.Kinematics.pos;
                    if (!flight.isActiveAndEnabled || !mate.isActiveAndEnabled || mate.target != target
                        || !mate.CanStartCircleCut(flight.context, now)
                        || !CircleCut.TryPickPoint(mate.circleRead, allyPos, ally.Dynamics.maxSpeed, mate.tactics, out var allyPoint))
                        continue;
                    // Each is measured to its own point, so two mates never both yield.
                    var allyDistanceSq = (allyPoint - allyPos).sqrMagnitude;
                    if (allyDistanceSq < distanceSq || allyDistanceSq == distanceSq && id.Value < self.Value) return;
                }
            }

            circleCut.Start(target.Id, from, point, maxSpeed, now);
        }

        private bool UpdateLockoutRush(AIContext ctx, in Situation situation, TacticalStance stance)
        {
            var sensed = ctx.Senses.Target;
            // A cloaked ship shows no warning flare, so it may not rush.
            if (!tactics.rushesLockout || !situation.targetGunLocked || sensed != target
                || stance is not (TacticalStance.Engage or TacticalStance.Press)
                || Situation.Myself(ctx).Lock.IsConcealed)
            {
                EndLockoutRush();
                return false;
            }

            var gun = sensed.Weapons.Primary;
            var lockout = (gun, gun.OverheatCycle.Value);
            if (answeredLockout != lockout)
            {
                EndLockoutRush();
                if (situation.distance > LockoutRushRange) return false;
                answeredLockout = lockout;
                rushTellTick = tickCounter;
                LockoutRushCommitted = true;
            }
            if (!LockoutRushCommitted) return false;

            var seconds = (tickCounter - rushTellTick) * Time.fixedDeltaTime;
            if (seconds < tactics.rushReaction) return false;
            if (seconds < tactics.rushReaction + tactics.rushMaxSeconds) return true;
            EndLockoutRush();
            return false;
        }

        private void EndLockoutRush()
        {
            if (!LockoutRushCommitted) return;
            LockoutRushCommitted = false;
            cachedDecision = null;
        }

        private int NextJuke()
        {
            if (recomputes++ % jukeEveryRecomputes == 0)
                jukeSign = rng.Next(2) == 0 ? -1 : 1;
            return jukeSign;
        }

        // Reflex overrides preserve the intended position and squad costs.
        private BrainDecision Reflexes(IShipStatus status, in BrainDecision job, bool keepBorder)
        {
            var self = status.Kinematics;
            var urgency = Evade(status, out var escapeHeading);
            var nav = job.nav.WithAimScale(1f - urgency);
            var leans = nav.hasPlanarVelocity || urgency > 0.05f;
            if (leans || keepBorder
                && Vector2.Distance(self.pos, arenaCenter) > borderRadius - ArchetypeSteering.BorderMargin)
            {
                var velocity = nav.hasPlanarVelocity ? nav.planarVelocity : self.vel;
                if (leans)
                    velocity = ArchetypeLaws.EvasionVelocity(velocity, escapeHeading, status.Dynamics.maxSpeed, urgency);
                if (keepBorder)
                    velocity = ArchetypeSteering.BorderTangentSteer(self.pos, velocity, arenaCenter, borderRadius);
                nav = nav.WithPlanar(velocity);
            }

            var evade = urgency > 0f && urgency >= EvadeKeystoneUrgency
                && Vector2.Angle(self.Forward, escapeHeading) <= EvadeKeystoneAlignment;
            return new BrainDecision(nav, job.engagePrimary, job.engageSecondary,
                evade && !nav.HoldsCourse ? KeystoneUse.Press : job.keystone, job.jump,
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
            return Mathf.InverseLerp(UrgencyFarTime, UrgencyNearTime, timeToImpact);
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
