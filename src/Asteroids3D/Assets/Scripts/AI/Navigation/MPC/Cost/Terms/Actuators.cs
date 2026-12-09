using AI.Navigation.Aim;
using Movement;
using Unity.Collections;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>
    /// Burst-compatible unified hybrid control-tape actuator transition and payoff model.
    /// <see cref="Rollout"/> steps it for candidate scoring, counterfactual refinement, and
    /// published squad trajectories alike, so all of them execute identical physics in live tick order (weapons then movement/keystone).
    /// </summary>
    public static class Actuators
    {
        private const float BaselineDps = 50f;
        private const float DamageNorm = 30f;
        private const float PursuitTurnRate = 1.15f;
        private const float PursuitClosingThreshold = 0.35f;
        private const float MinPursuitSpeedSq = 2.25f;
        // A yank's engine cut is priced as an ion mine's stall.
        private const float StallValuePerSecond = 15f;
        private const float LosClearance = 0.15f;

        public struct RolloutState
        {
            public float primaryStress;
            public float primaryCd;
            public float primaryCoolDelay;
            public float primaryCharge;
            public float primaryRegenTimer;
            public int primaryAmmo;
            public byte primaryCharging;
            public byte primaryOverheated;
            public byte primaryVenting;
            // -1 until set; their gap is the voluntary wait a discharge is priced for.
            public int primaryFeasibleStep;
            public int primaryStartStep;

            public float secondaryStress;
            public float secondaryCd;
            public float secondaryRegenTimer;
            public int secondaryAmmo;

            public float keystoneCd;
            public float keystoneCharge;
            public byte keystoneLaunchImmediate;
            public float keystoneActive;
            public float2 launchDir;
            public byte concealed;
            public byte peekRevealed;
            public byte contactScored;

            public byte droppedHazard;
            public float2 droppedHazardPos;
            public float droppedHazardRadius;
            public float droppedHazardTriggerRadius;
            public float droppedHazardArming;
            public float droppedHazardValue;
            public byte liveHazardMask;
            public float liveHazardArm0;
            public float liveHazardArm1;
            public float liveHazardArm2;
            public float liveHazardArm3;
            public float liveHazardExp0;
            public float liveHazardExp1;
            public float liveHazardExp2;
            public float liveHazardExp3;
            public byte droppedHazardHit;

            public float2 pursuitPos;
            public float2 pursuitVel;
            public float yankIn;
            public float enemyEnginesOut;

            public byte step0PrimaryIntent;
            public byte step0SecondaryIntent;
            public byte step0KeystoneIntent;
            public byte pendingChargeFired;
        }

        // A live charge is the weapon's to drop through its own fire plan, never one noisy solve's.
        internal static bool CommittedToLiveCharge(in ActuatorPack pack) =>
            pack.primary.active != 0 && pack.primary.chargeTime > 0f && pack.primary.isChargingNow != 0;

        public static RolloutState InitRollout(in ActuatorPack pack, float2 enemyPos, float2 enemyVel)
        {
            var primaryCharging = (byte)(pack.primary.active != 0 && pack.primary.isChargingNow != 0 && pack.primary.chargeTime > 0f ? 1 : 0);
            var launchImmediate = (byte)(pack.keystone.active != 0 && pack.keystone.launchesNextStep != 0 ? 1 : 0);
            var keystoneCharge = launchImmediate != 0
                ? 0f
                : pack.keystone.active != 0 && pack.keystone.isChargingNow != 0
                    ? math.max(pack.keystone.chargeRemaining, 0.02f)
                    : 0f;
            var keystoneActive = pack.keystone.active != 0 && pack.keystone.isActiveNow != 0
                ? math.max(pack.keystone.activeRemaining, 0.02f)
                : 0f;
            var concealed = (byte)(keystoneActive > 0f && pack.keystone.exposureScale < 0.05f ? 1 : 0);

            var primaryRegen = (pack.primary.resourceKind == ResourceKind.PerRound || pack.primary.resourceKind == ResourceKind.Sequential)
                && pack.primary.reloadTime > 0f && pack.primary.nextRoundRemaining > 0f
                ? math.max(0f, pack.primary.reloadTime - pack.primary.nextRoundRemaining)
                : 0f;
            var secondaryRegen = (pack.secondary.resourceKind == ResourceKind.PerRound || pack.secondary.resourceKind == ResourceKind.Sequential)
                && pack.secondary.reloadTime > 0f && pack.secondary.nextRoundRemaining > 0f
                ? math.max(0f, pack.secondary.reloadTime - pack.secondary.nextRoundRemaining)
                : 0f;

            return new RolloutState
            {
                primaryStress = math.saturate(pack.primary.resourceStress),
                primaryCd = math.max(0f, pack.primary.cooldownRemaining),
                primaryCoolDelay = math.max(0f, pack.primary.coolDelayRemaining),
                primaryCharge = math.saturate(pack.primary.chargeProgress),
                primaryRegenTimer = primaryRegen,
                primaryAmmo = pack.primary.ammoCount > 0 || pack.primary.maxAmmo > 0 ? pack.primary.ammoCount : 1,
                primaryCharging = primaryCharging,
                primaryOverheated = pack.primary.overheated,
                primaryVenting = pack.primary.venting,
                primaryFeasibleStep = -1,
                primaryStartStep = -1,
                secondaryStress = math.saturate(pack.secondary.resourceStress),
                secondaryCd = math.max(0f, pack.secondary.cooldownRemaining),
                secondaryRegenTimer = secondaryRegen,
                secondaryAmmo = pack.secondary.ammoCount > 0 || pack.secondary.maxAmmo > 0 ? pack.secondary.ammoCount : 1,
                keystoneCd = math.max(0f, pack.keystone.cooldownRemaining),
                keystoneCharge = keystoneCharge,
                keystoneLaunchImmediate = launchImmediate,
                keystoneActive = keystoneActive,
                launchDir = pack.keystone.launchDir,
                concealed = concealed,
                liveHazardArm0 = pack.hazard0.armingRemaining,
                liveHazardArm1 = pack.hazard1.armingRemaining,
                liveHazardArm2 = pack.hazard2.armingRemaining,
                liveHazardArm3 = pack.hazard3.armingRemaining,
                liveHazardExp0 = pack.hazard0.expiryRemaining,
                liveHazardExp1 = pack.hazard1.expiryRemaining,
                liveHazardExp2 = pack.hazard2.expiryRemaining,
                liveHazardExp3 = pack.hazard3.expiryRemaining,
                pursuitPos = enemyPos,
                pursuitVel = enemyVel,
            };
        }

        public static CandidateAction SampleCandidateAction(int candidateIndex, int horizon,
            in CandidateAction warmStart, in ActuatorPack pack, bool isIncumbent, bool isProposal, bool isRockPeekProposal,
            bool isKeystoneCommitProposal, bool isKeystoneHoldProposal, bool isHazardDropProposal,
            ref Unity.Mathematics.Random rng)
        {
            var primaryIsCharge = pack.primary.active != 0 && pack.primary.chargeTime > 0f;
            var stealthKit = pack.keystone.active != 0 && pack.keystone.exposureScale < 0.05f;
            var currentlyConcealed = stealthKit && pack.keystone.isActiveNow != 0;
            var forceKey = pack.keystone.active != 0 && pack.keystone.forceTrigger != 0;

            CandidateAction action;
            if (isIncumbent)
            {
                action = warmStart;
                if (pack.primary.active != 0 && !primaryIsCharge && !currentlyConcealed)
                    action.primaryFire = 1;
            }
            else if (isKeystoneCommitProposal)
            {
                action = new CandidateAction
                {
                    primaryFire = (byte)(pack.primary.active != 0 && !primaryIsCharge ? 1 : 0),
                    primaryStep = 0,
                    keystoneFire = 1,
                    keystoneStep = 0,
                };
            }
            else if (isKeystoneHoldProposal)
            {
                action = new CandidateAction
                {
                    primaryFire = (byte)(pack.primary.active != 0 && (primaryIsCharge || !currentlyConcealed) ? 1 : 0),
                    primaryStep = 0,
                    keystoneFire = 0,
                };
            }
            else if (isHazardDropProposal)
            {
                action = new CandidateAction
                {
                    primaryFire = (byte)(pack.primary.active != 0 && (primaryIsCharge || !currentlyConcealed) ? 1 : 0),
                    primaryStep = 0,
                    secondaryFire = 1,
                    secondaryStep = 0,
                };
            }
            else if (isProposal)
            {
                action = new CandidateAction
                {
                    primaryFire = (byte)(pack.primary.active != 0 && (primaryIsCharge || !currentlyConcealed) ? 1 : 0),
                    primaryStep = 0,
                };
                if (isRockPeekProposal && stealthKit && pack.keystone.canTriggerNow != 0)
                {
                    action.keystoneFire = 1;
                    action.keystoneStep = 0;
                }
            }
            else
            {
                action = default;
                var maxDelay = math.max(1, math.min(horizon - 1, 8));
                var maxKeyDelay = math.max(1, math.min(horizon - 1, 4));

                if (pack.primary.active != 0)
                {
                    if (primaryIsCharge)
                    {
                        var roll = rng.NextFloat();
                        if (roll < 0.35f)
                        {
                            action.primaryFire = 1;
                            action.primaryStep = 0;
                        }
                        else if (roll < 0.80f)
                        {
                            action.primaryFire = 1;
                            action.primaryStep = (byte)rng.NextInt(1, maxDelay + 1);
                        }
                    }
                    else
                    {
                        action.primaryFire = currentlyConcealed && rng.NextFloat() < 0.50f ? (byte)0 : (byte)1;
                        action.primaryStep = 0;
                    }
                }

                if (pack.secondary.active != 0 && pack.secondary.canTriggerNow != 0 && rng.NextFloat() < 0.35f)
                {
                    action.secondaryFire = 1;
                    action.secondaryStep = rng.NextFloat() < 0.50f ? (byte)0 : (byte)rng.NextInt(1, maxKeyDelay + 1);
                }

                if (pack.keystone.active != 0 && pack.keystone.canTriggerNow != 0 && rng.NextFloat() < 0.32f)
                {
                    action.keystoneFire = 1;
                    action.keystoneStep = 0;
                    if (stealthKit && rng.NextFloat() < 0.25f)
                        action.primaryFire = 0;
                }
            }

            if (CommittedToLiveCharge(in pack))
            {
                action.primaryFire = 1;
                action.primaryStep = 0;
            }

            if (forceKey)
            {
                action.keystoneFire = 1;
                action.keystoneStep = 0;
            }
            return action;
        }

        /// <summary>
        /// Executes one coupled rollout step in live tick order: advances timers, resolves weapons
        /// (reveals and engine cuts), then resolves keystone activation/sustain and movement integration.
        /// Returns the actuator payoff; <paramref name="stage"/> carries what the stage cost reads from this step.
        /// Set <paramref name="evaluateCosts"/> to false for fast states-only trajectory replay.
        /// </summary>
        public static float StepTransition(ref RolloutState rs, in CandidateAction action, in ActuatorPack pack,
            in State current, in Control rawControl, in Dynamics baseDynamics,
            in CostInput input, in Config cfg, int step, float stepTime, float stepDt, bool hasEnemy,
            out State nextState, out Control appliedControl, out Cost.StageEffects stage, bool evaluateCosts = true,
            float2 externalAccel = default)
        {
            appliedControl = rawControl;
            var stepDynamics = baseDynamics;
            var velDelta = float2.zero;
            var exposureScale = 1f;
            var exemptEnemyCollision = false;

            var costDelta = 0f;
            var firingPrimaryThisStep = false;
            var tRamp = cfg.horizon > 1 ? step / (float)(cfg.horizon - 1) : 0f;
            var stepRamp = 1f + math.pow(tRamp, cfg.terminalCurve) * math.max(0f, cfg.terminalMultiplier);
            var midRamp = 1f + 0.5f * math.max(0f, cfg.terminalMultiplier);
            var payoffScale = cfg.wActuatorPayoff * math.max(midRamp, stepRamp);
            // Flat one-shot payoff, slightly higher sooner, so the receding horizon starts the shot.
            var burstScale = cfg.wActuatorPayoff * (1f + 0.85f * math.max(0f, cfg.terminalMultiplier));
            var oneShotScale = burstScale * (1f - 0.15f * tRamp);

            var nose = new float2(-math.sin(current.yaw), math.cos(current.yaw));
            var ePos = rs.pursuitPos;
            var eVel = rs.pursuitVel;
            var enemyYaw = hasEnemy ? input.enemyYaw + input.enemyYawRate * stepTime : float.NaN;
            if (hasEnemy && input.enemyStates.IsCreated && step < input.enemyStateCount)
                enemyYaw = input.enemyStates[step].yaw;

            // 1. Advance timers on subsequent steps.
            if (step > 0)
            {
                rs.primaryCd = math.max(0f, rs.primaryCd - stepDt);
                rs.secondaryCd = math.max(0f, rs.secondaryCd - stepDt);
                rs.keystoneCd = math.max(0f, rs.keystoneCd - stepDt);
                if (rs.primaryCoolDelay > 0f)
                    rs.primaryCoolDelay = math.max(0f, rs.primaryCoolDelay - stepDt);

                // Magazine reload completes when cooldown hits 0 at 0 ammo (only if authored reloadTime > 0).
                if (pack.primary.resourceKind == ResourceKind.Magazine && pack.primary.reloadTime > 0f
                    && rs.primaryAmmo <= 0 && rs.primaryCd <= 0f)
                {
                    rs.primaryAmmo = math.max(1, pack.primary.maxAmmo);
                    rs.primaryStress = 0f;
                }
                if (pack.secondary.resourceKind == ResourceKind.Magazine && pack.secondary.reloadTime > 0f
                    && rs.secondaryAmmo <= 0 && rs.secondaryCd <= 0f)
                {
                    rs.secondaryAmmo = math.max(1, pack.secondary.maxAmmo);
                    rs.secondaryStress = 0f;
                }

                // Per-round and sequential regeneration add 1 round per reloadTime.
                if ((pack.primary.resourceKind == ResourceKind.PerRound || pack.primary.resourceKind == ResourceKind.Sequential)
                    && pack.primary.reloadTime > 0f && rs.primaryAmmo < pack.primary.maxAmmo)
                {
                    rs.primaryRegenTimer += stepDt;
                    while (rs.primaryRegenTimer >= pack.primary.reloadTime && rs.primaryAmmo < pack.primary.maxAmmo)
                    {
                        rs.primaryRegenTimer -= pack.primary.reloadTime;
                        rs.primaryAmmo++;
                        rs.primaryStress = 1f - rs.primaryAmmo / (float)math.max(1, pack.primary.maxAmmo);
                    }
                }
                if ((pack.secondary.resourceKind == ResourceKind.PerRound || pack.secondary.resourceKind == ResourceKind.Sequential)
                    && pack.secondary.reloadTime > 0f && rs.secondaryAmmo < pack.secondary.maxAmmo)
                {
                    rs.secondaryRegenTimer += stepDt;
                    while (rs.secondaryRegenTimer >= pack.secondary.reloadTime && rs.secondaryAmmo < pack.secondary.maxAmmo)
                    {
                        rs.secondaryRegenTimer -= pack.secondary.reloadTime;
                        rs.secondaryAmmo++;
                        rs.secondaryStress = 1f - rs.secondaryAmmo / (float)math.max(1, pack.secondary.maxAmmo);
                    }
                }

                if (rs.droppedHazard != 0 && rs.droppedHazardArming > 0f)
                    rs.droppedHazardArming = math.max(0f, rs.droppedHazardArming - stepDt);
                if (rs.liveHazardArm0 > 0f) rs.liveHazardArm0 = math.max(0f, rs.liveHazardArm0 - stepDt);
                if (rs.liveHazardArm1 > 0f) rs.liveHazardArm1 = math.max(0f, rs.liveHazardArm1 - stepDt);
                if (rs.liveHazardArm2 > 0f) rs.liveHazardArm2 = math.max(0f, rs.liveHazardArm2 - stepDt);
                if (rs.liveHazardArm3 > 0f) rs.liveHazardArm3 = math.max(0f, rs.liveHazardArm3 - stepDt);

                AdvanceHazardExpiry(ref rs.liveHazardExp0, stepDt, 1, ref rs.liveHazardMask);
                AdvanceHazardExpiry(ref rs.liveHazardExp1, stepDt, 2, ref rs.liveHazardMask);
                AdvanceHazardExpiry(ref rs.liveHazardExp2, stepDt, 4, ref rs.liveHazardMask);
                AdvanceHazardExpiry(ref rs.liveHazardExp3, stepDt, 8, ref rs.liveHazardMask);
            }

            var shotDmgScale = rs.keystoneActive > 0f && pack.keystone.activeShotDamageScale > 1f
                ? pack.keystone.activeShotDamageScale
                : 1f;
            var stealthCharge = pack.keystone.active != 0 && pack.keystone.exposureScale < 0.05f
                && pack.primary.active != 0 && pack.primary.chargeTime > 0f && pack.primary.needsLos != 0;
            var scheduledKey = action.keystoneFire != 0 && (stealthCharge ? step >= action.keystoneStep : step == action.keystoneStep);
            var forceKey = pack.keystone.forceTrigger != 0 && step == 0;
            var wantsKeystoneTrigger = hasEnemy && pack.keystone.active != 0 && (scheduledKey || forceKey)
                && rs.keystoneCd <= 0f && rs.keystoneActive <= 0f && rs.keystoneCharge <= 0f && rs.keystoneLaunchImmediate == 0;
            if (wantsKeystoneTrigger && stealthCharge && !forceKey)
                wantsKeystoneTrigger = CanCloakForCharge(in current, ePos, in pack, in baseDynamics, in input, stepTime);
            // On a Stealth activation step, hold concealment-breaking fire so the ship cloaks silently instead of firing then cloaking.
            // A charge-up reveals only when it discharges, so it may start or keep charging as the ship cloaks.
            var activatingStealthNow = wantsKeystoneTrigger && pack.keystone.exposureScale < 0.05f;

            // 2. Primary weapon evaluation (executes before MovementController/keystone in live ticks).
            if (hasEnemy && pack.primary.active != 0)
            {
                var spec = pack.primary;
                var holdForStealthActivation = activatingStealthNow && spec.breaksConcealment != 0 && spec.chargeTime <= 0f;
                if (spec.chargeTime > 0f)
                {
                    // Concealment spent without a clear shot cannot earn its payoff.
                    if (evaluateCosts && stealthCharge && pack.keystone.isActiveNow != 0 && rs.concealed != 0 && rs.primaryCd <= 0f
                        && TryFindBlocker(current.pos, ePos, in input, spec.beamRadius, out _, stepTime))
                        costDelta += burstScale * 0.55f;
                    var startable = rs.primaryCharging == 0 && rs.primaryCd <= 0f
                        && ChargeCanStart(in spec, current.pos, nose, ePos, in input, stepTime);
                    if (startable && rs.primaryFeasibleStep < 0) rs.primaryFeasibleStep = step;

                    // Live ChargeTime drains any partial charge immediately when trigger is released.
                    if (rs.primaryCharging != 0 && (action.primaryFire == 0 || holdForStealthActivation))
                    {
                        DropCharge(ref rs);
                    }
                    else if (rs.primaryCharging != 0
                        && !ChargeHolds(in spec, rs.primaryCharge, current.pos, nose, ePos, in input, stepTime))
                    {
                        // The weapon's own fire plan drops it, so a live charge keeps the trigger for the weapon to release.
                        if (step == 0) rs.step0PrimaryIntent = 1;
                        DropCharge(ref rs);
                    }
                    else if (startable && action.primaryFire != 0 && !holdForStealthActivation && step >= action.primaryStep)
                    {
                        rs.primaryCharging = 1;
                        rs.primaryStartStep = step;
                        if (step == 0) rs.step0PrimaryIntent = 1;
                    }
                    else if (rs.primaryCharging != 0 && step == 0 && action.primaryFire != 0 && !holdForStealthActivation)
                    {
                        rs.step0PrimaryIntent = 1;
                    }

                    if (rs.primaryCharging != 0)
                    {
                        firingPrimaryThisStep = true;
                        appliedControl.thrust *= spec.chargeThrustScale;
                        appliedControl.strafe *= spec.chargeThrustScale;
                        rs.primaryCharge += stepDt / math.max(spec.chargeTime, 0.05f);
                        var discharged = rs.primaryCharge >= 1f;
                        var terminalCharge = step == cfg.horizon - 1 && stealthCharge;
                        if (evaluateCosts && (discharged || terminalCharge))
                        {
                            var hitProb = EvaluateHitProbability(in spec, current.pos, current.yaw, ePos, eVel,
                                pack.targetRadius, in input, step, stepTime, out var losClear);
                            // A peek buys sustained sight, not the gunner's current occluded confidence.
                            if (stealthCharge)
                            {
                                var confidence = pack.fireConfidence > 0f ? math.saturate(pack.fireConfidence) : 1f;
                                hitProb /= confidence;
                            }
                            var continuation = discharged ? 1f : 1f / (2f - rs.primaryCharge);
                            var margin = hitProb - ShadowPrice(rs.primaryStress, in cfg);
                            if (losClear && margin > 0f)
                            {
                                var burstValue = (spec.damage * shotDmgScale / DamageNorm) * margin;
                                costDelta -= oneShotScale * burstValue * 4.5f * continuation;
                                // Waiting to start a startable charge costs more than the thrust the wait keeps.
                                var voluntaryDelay = rs.primaryStartStep >= 0
                                    ? math.max(0, rs.primaryStartStep - rs.primaryFeasibleStep)
                                    : 0;
                                costDelta += burstScale * 0.55f * voluntaryDelay;
                                if (discharged) rs.pendingChargeFired = 1;
                            }
                            else if (discharged)
                            {
                                costDelta += oneShotScale * 1.4f;
                            }
                        }
                        if (discharged)
                        {
                            if (!evaluateCosts) rs.pendingChargeFired = 1;
                            if (spec.breaksConcealment != 0 && rs.concealed != 0)
                            {
                                if (stealthCharge && TryFindBlocker(current.pos, ePos, in input,
                                        spec.beamRadius + baseDynamics.shipRadius, out _, stepTime))
                                    rs.peekRevealed = 1;
                                rs.concealed = 0;
                                rs.keystoneActive = 0f;
                            }
                            DropCharge(ref rs);
                            rs.primaryCd = math.max(spec.cadenceSeconds, 0.5f);
                            rs.primaryStress = math.saturate(rs.primaryStress + spec.stressPerUse);
                        }
                    }
                }
                else if (spec.dropsHazard == 0 && action.primaryFire != 0 && !holdForStealthActivation)
                {
                    var usesAmmo = spec.resourceKind == ResourceKind.Magazine
                        || spec.resourceKind == ResourceKind.PerRound
                        || spec.resourceKind == ResourceKind.Sequential;
                    var ventBlocks = spec.resourceKind == ResourceKind.Heat && spec.usesVenting != 0
                        && (rs.primaryVenting != 0 || rs.primaryStress + spec.stressPerUse >= 1f - 1e-4f);
                    if (ventBlocks) rs.primaryVenting = 1;
                    var canShootNow = rs.primaryOverheated == 0 && !ventBlocks && (!usesAmmo || rs.primaryAmmo > 0);
                    var resourceThreshold = PrimaryResourceThreshold(in spec, rs.primaryStress, rs.primaryAmmo, in cfg);
                    var gateThreshold = CloakBreakGate(in spec, rs.concealed != 0, rs.keystoneActive, resourceThreshold);

                    // Step 0 tactical authorization does NOT veto on cooldown (so TurboLasers spin up & Rippers run full cadence).
                    if (step == 0 && !ventBlocks && rs.primaryOverheated == 0)
                    {
                        if (rs.concealed == 0 || spec.breaksConcealment == 0)
                        {
                            if (spec.resourceKind != ResourceKind.Heat || rs.primaryStress < 0.72f)
                            {
                                rs.step0PrimaryIntent = 1;
                            }
                            else
                            {
                                var p0 = EvaluateHitProbability(in spec, current.pos, current.yaw, ePos, eVel,
                                    pack.targetRadius, in input, 0, 0f, out var los0);
                                if (los0 && p0 > gateThreshold) rs.step0PrimaryIntent = 1;
                            }
                        }
                        else
                        {
                            var p0 = EvaluateHitProbability(in spec, current.pos, current.yaw, ePos, eVel,
                                pack.targetRadius, in input, 0, 0f, out var los0);
                            if (canShootNow && los0 && p0 > gateThreshold) rs.step0PrimaryIntent = 1;
                        }
                    }

                    if (canShootNow && rs.primaryCd <= 0.01f)
                    {
                        var hitProb = EvaluateHitProbability(in spec, current.pos, current.yaw, ePos, eVel,
                            pack.targetRadius, in input, step, stepTime, out var losClear);
                        var margin = hitProb - resourceThreshold;
                        if (losClear && hitProb > gateThreshold && margin > 0f)
                        {
                            var cadence = math.max(spec.cadenceSeconds, 0.04f);
                            var shotsInStep = math.max(1, (int)math.floor((stepDt + 1e-4f) / cadence));

                            // Cap batch shots by available ammo/heat headroom before scoring payoff.
                            if (usesAmmo)
                            {
                                shotsInStep = math.min(shotsInStep, rs.primaryAmmo);
                            }
                            else if (spec.resourceKind == ResourceKind.Heat && spec.stressPerUse > 1e-4f)
                            {
                                var headroom = math.max(0f, 1f - rs.primaryStress);
                                var maxShots = spec.usesVenting != 0
                                    ? (int)math.floor((headroom - 1e-4f) / spec.stressPerUse)
                                    : (int)math.ceil(headroom / spec.stressPerUse);
                                shotsInStep = math.min(shotsInStep, math.max(0, maxShots));
                            }

                            if (shotsInStep > 0)
                            {
                                if (evaluateCosts)
                                {
                                    var dpsFactor = math.min((spec.damage * shotDmgScale / cadence) / BaselineDps, 2.2f);
                                    var meanStepDt = math.max(cfg.dt * 0.5f * (1f + math.max(1f, cfg.horizonStretch)), 0.05f);
                                    var totalHorizonTime = math.max(1, cfg.horizon) * meanStepDt;
                                    var creditedSeconds = math.min(shotsInStep * cadence, math.max(stepDt, totalHorizonTime - stepTime));
                                    var cadenceSpan = creditedSeconds / meanStepDt;
                                    costDelta -= payoffScale * dpsFactor * margin * cadenceSpan * 2.4f;
                                }
                                firingPrimaryThisStep = true;
                                rs.primaryCd = shotsInStep * cadence;

                                if (spec.resourceKind == ResourceKind.Heat)
                                {
                                    rs.primaryStress = math.saturate(rs.primaryStress + spec.stressPerUse * shotsInStep);
                                    if (rs.primaryStress >= 0.999f)
                                    {
                                        rs.primaryOverheated = 1;
                                        rs.primaryCoolDelay = spec.overheatPenaltyTime > 0f ? spec.overheatPenaltyTime : spec.coolDownDelay;
                                    }
                                    else
                                    {
                                        rs.primaryCoolDelay = spec.coolDownDelay;
                                        if (spec.usesVenting != 0 && rs.primaryStress + spec.stressPerUse >= 1f - 1e-4f)
                                            rs.primaryVenting = 1;
                                    }
                                }
                                else if (usesAmmo)
                                {
                                    rs.primaryAmmo = math.max(0, rs.primaryAmmo - shotsInStep);
                                    rs.primaryStress = rs.primaryAmmo <= 0 ? 1f : 1f - rs.primaryAmmo / (float)math.max(1, spec.maxAmmo);
                                    if (spec.resourceKind == ResourceKind.Magazine && rs.primaryAmmo <= 0 && spec.reloadTime > 0f)
                                        rs.primaryCd = math.max(spec.reloadTime, cadence);
                                }

                                if (spec.breaksConcealment != 0 && rs.concealed != 0)
                                {
                                    rs.concealed = 0;
                                    rs.keystoneActive = 0f;
                                }
                            }
                        }
                    }
                }
            }

            // 3. Secondary weapon evaluation (ordnance: IonMines, Grenades, Missiles).
            if (hasEnemy && pack.secondary.active != 0 && action.secondaryFire != 0)
            {
                var spec = pack.secondary;
                var holdForStealthActivation = activatingStealthNow && spec.breaksConcealment != 0;
                var secUsesAmmo = spec.resourceKind == ResourceKind.Magazine
                    || spec.resourceKind == ResourceKind.PerRound
                    || spec.resourceKind == ResourceKind.Sequential;
                var secHasAmmo = !secUsesAmmo || rs.secondaryAmmo > 0;
                if (!holdForStealthActivation)
                {
                    if (spec.dropsHazard != 0)
                    {
                        if (step == action.secondaryStep && secHasAmmo && rs.secondaryCd <= 0.01f && rs.droppedHazard == 0)
                        {
                            var dist = math.distance(current.pos, ePos);
                            if (dist >= spec.minRange && dist <= spec.maxRange)
                            {
                                var flightTime = spec.projectileSpeed > 0f ? dist / spec.projectileSpeed : 0f;
                                var dropPos = spec.projectileSpeed > 0f
                                    ? ePos + eVel * math.min(flightTime, 1.2f)
                                    : current.pos - nose * (baseDynamics.shipRadius + spec.hazardDropGap);
                                var losOk = spec.needsLos == 0 || HasClearLos(current.pos, dropPos, in input, stepTime);
                                if (losOk)
                                {
                                    rs.droppedHazard = 1;
                                    rs.droppedHazardPos = dropPos;
                                    rs.droppedHazardRadius = math.max(spec.hazardRadius, 2f);
                                    rs.droppedHazardTriggerRadius = spec.hazardTriggerRadius > 0f ? spec.hazardTriggerRadius : rs.droppedHazardRadius;
                                    rs.droppedHazardArming = math.max(spec.hazardArmTime, flightTime);
                                    rs.droppedHazardValue = math.max(spec.hazardValue, 25f);
                                    rs.secondaryAmmo = math.max(0, rs.secondaryAmmo - 1);
                                    rs.secondaryStress = rs.secondaryAmmo <= 0 ? 1f : 1f - rs.secondaryAmmo / (float)math.max(1, spec.maxAmmo);
                                    rs.secondaryCd = math.max(spec.cadenceSeconds, 1f);
                                    if (evaluateCosts) costDelta += payoffScale * 0.22f;
                                    if (spec.breaksConcealment != 0 && rs.concealed != 0)
                                    {
                                        rs.concealed = 0;
                                        rs.keystoneActive = 0f;
                                    }
                                    if (step == 0) rs.step0SecondaryIntent = 1;
                                }
                            }
                        }
                    }
                    else if (step >= action.secondaryStep && secHasAmmo && rs.secondaryCd <= 0.01f)
                    {
                        var hitProb = EvaluateHitProbability(in spec, current.pos, current.yaw, ePos, eVel,
                            pack.targetRadius, in input, step, stepTime, out var losClear);
                        var resourceThreshold = SecondaryResourceThreshold(rs.secondaryAmmo, in cfg);
                        var gateThreshold = CloakBreakGate(in spec, rs.concealed != 0, rs.keystoneActive, resourceThreshold);
                        var margin = hitProb - resourceThreshold;
                        if (losClear && hitProb > gateThreshold && margin > 0f)
                        {
                            if (evaluateCosts)
                            {
                                var value = spec.damage * shotDmgScale + spec.yankEnginesOut * StallValuePerSecond;
                                costDelta -= oneShotScale * (value / DamageNorm) * margin * 2.2f;
                            }
                            if (spec.yankImpulse > 0f)
                            {
                                var flight = spec.projectileSpeed > 0f ? math.distance(current.pos, ePos) / spec.projectileSpeed : 0f;
                                rs.yankIn = flight + spec.yankDelay + 1e-4f;
                            }
                            rs.secondaryAmmo = math.max(0, rs.secondaryAmmo - 1);
                            rs.secondaryStress = rs.secondaryAmmo <= 0 ? 1f : 1f - rs.secondaryAmmo / (float)math.max(1, spec.maxAmmo);
                            // A busy hook holds the next shot until its yank lands.
                            rs.secondaryCd = math.max(math.max(spec.cadenceSeconds, 0.35f), rs.yankIn);
                            if (spec.breaksConcealment != 0 && rs.concealed != 0)
                            {
                                rs.concealed = 0;
                                rs.keystoneActive = 0f;
                            }
                            if (step == 0) rs.step0SecondaryIntent = 1;
                        }
                    }
                }
            }

            // A landed yank pulls both hulls together along the line and cuts the hooked ship's engines.
            if (rs.yankIn > 0f)
            {
                rs.yankIn -= stepDt;
                if (rs.yankIn <= 0f)
                {
                    rs.yankIn = 0f;
                    var line = ePos - current.pos;
                    if (math.lengthsq(line) > 1e-6f)
                    {
                        var dir = math.normalize(line);
                        var impulse = pack.secondary.yankImpulse;
                        if (baseDynamics.mass > 1e-4f) velDelta += dir * (impulse / baseDynamics.mass);
                        if (pack.targetMass > 1e-4f) rs.pursuitVel -= dir * (impulse / pack.targetMass);
                        rs.enemyEnginesOut = pack.secondary.yankEnginesOut;
                    }
                }
            }

            // 4. Keystone activation & phase execution (MovementController discards keystone press if weapons cut engines).
            var enginesCut = rs.primaryCharging != 0 && pack.primary.chargeThrustScale <= 0.01f;
            if (wantsKeystoneTrigger && !enginesCut)
            {
                if (evaluateCosts)
                    costDelta += payoffScale * (pack.keystone.seeksContact != 0 ? 1.2f : 0.24f);
                if (pack.keystone.chargeTime > 0f)
                {
                    rs.keystoneCharge = pack.keystone.chargeTime;
                }
                else
                {
                    rs.keystoneActive = math.max(pack.keystone.activeTime, stepDt);
                    if (pack.keystone.exposureScale < 0.05f) rs.concealed = 1;
                    if (pack.keystone.launchImpulse > 0f && baseDynamics.mass > 1e-4f)
                    {
                        rs.launchDir = nose;
                        velDelta += rs.launchDir * (pack.keystone.launchImpulse / baseDynamics.mass);
                    }
                }
                rs.keystoneCd = pack.keystone.recoveryPerSec > 1e-4f ? 1f / pack.keystone.recoveryPerSec : 6f;
                if (step == 0) rs.step0KeystoneIntent = 1;
            }

            // The ram launches on the step boundary nearest the live brake's end.
            var ramJustLaunched = false;
            if (rs.keystoneLaunchImmediate != 0 || rs.keystoneCharge > 0f && rs.keystoneCharge <= 0.5f * stepDt)
            {
                rs.keystoneLaunchImmediate = 0;
                rs.keystoneCharge = 0f;
                rs.keystoneActive = math.max(pack.keystone.activeTime, stepDt);
                ramJustLaunched = true;
                if (pack.keystone.exposureScale < 0.05f) rs.concealed = 1;
                if (pack.keystone.launchImpulse > 0f && baseDynamics.mass > 1e-4f)
                {
                    rs.launchDir = nose;
                    velDelta += rs.launchDir * (pack.keystone.launchImpulse / baseDynamics.mass);
                }
            }
            else if (rs.keystoneCharge > 0f)
            {
                appliedControl.thrust *= pack.keystone.chargeThrustScale;
                appliedControl.strafe *= pack.keystone.chargeThrustScale;
                if (pack.keystone.chargeThrustScale <= 0.01f && pack.keystone.seeksContact != 0)
                {
                    var frac = math.saturate(stepDt / math.max(rs.keystoneCharge, stepDt));
                    velDelta -= current.vel * frac;
                }
                exposureScale = math.min(exposureScale, pack.keystone.exposureScale);
                if (pack.keystone.seeksContact != 0) exemptEnemyCollision = true;

                rs.keystoneCharge = math.max(0f, rs.keystoneCharge - stepDt);
                if (rs.keystoneCharge <= 0f) rs.keystoneLaunchImmediate = 1;
            }

            // The window can close partway through a step; the surge and the contact sweep stop with it.
            var windowDt = math.min(stepDt, rs.keystoneActive);
            if (rs.keystoneActive > 0f)
            {
                var spdScale = pack.keystone.activeSpeedScale > 0f ? pack.keystone.activeSpeedScale : 1f;
                var thrScale = pack.keystone.activeThrustScale > 0f ? pack.keystone.activeThrustScale : 1f;
                var manScale = pack.keystone.activeManeuverabilityScale > 0f ? pack.keystone.activeManeuverabilityScale : 1f;
                if (spdScale != 1f || thrScale != 1f || manScale != 1f)
                    stepDynamics = baseDynamics.Scaled(spdScale, thrScale, manScale);

                if (!ramJustLaunched && pack.keystone.surgeAcceleration > 0f)
                {
                    var dir = math.lengthsq(rs.launchDir) > 0.25f ? rs.launchDir : nose;
                    velDelta += dir * (pack.keystone.surgeAcceleration * windowDt);
                }
                if (pack.keystone.seeksContact != 0)
                {
                    exemptEnemyCollision = true;
                    appliedControl.thrust = 1f;
                }
                exposureScale = math.min(exposureScale, rs.concealed != 0 ? 0f : pack.keystone.exposureScale);
            }
            else if (pack.keystone.seeksContact != 0 && rs.contactScored != 0)
            {
                exemptEnemyCollision = true;
            }
            // The terminal ramp prices a state that persists; a peek's reveal ends when it ducks back behind the rock.
            if (rs.peekRevealed != 0)
                exposureScale = math.min(exposureScale, 1f / stepRamp);

            // Recompute live AimServo yaw using post-fire, post-keystone stepDynamics (except during live RamDash).
            var ramLocksHeading = pack.keystone.seeksContact != 0 && rs.keystoneActive > 0f;
            if (input.aimReference.live && !ramLocksHeading)
            {
                var aimHeading = input.aimReference.heading + input.aimReference.rate * stepTime;
                var aimRate = input.aimReference.rate;
                var aimTau = cfg.aimServoTau;
                var aimKp = cfg.aimServoKp;
                if (hasEnemy && pack.primary.active != 0 && pack.primary.chargeTime > 0f
                    && pack.primary.projectileSpeed <= 0f)
                {
                    var toEnemy = ePos - current.pos;
                    var rangeSq = math.lengthsq(toEnemy);
                    if (step > 0 && rangeSq > 0.01f)
                    {
                        var aimOffset = input.aimReference.heading - (input.initialBearingRad + math.PI * 0.5f);
                        aimHeading = math.atan2(-toEnemy.x, toEnemy.y) + aimOffset;
                        var relativeVel = eVel - current.vel;
                        aimRate = (toEnemy.x * relativeVel.y - toEnemy.y * relativeVel.x) / rangeSq;
                    }
                    // The coarse rollout steps require slower feedback than live physics ticks.
                    aimTau = math.max(aimTau, 2f * stepDt);
                    aimKp = math.min(aimKp, 0.5f / stepDt);
                }
                appliedControl.yawTorque = AimServo.YawTorque(current.yaw, current.yawRate,
                    aimHeading, aimRate, in stepDynamics,
                    cfg.aimServoAccelFraction, aimTau, aimKp);
            }

            // 5. Incoming-threat cost (enemy nose cone with clear LOS within 32u).
            if (evaluateCosts && hasEnemy && cfg.wActuatorPayoff > 0f && exposureScale > 0f)
            {
                var fromEnemy = current.pos - ePos;
                var distSq = math.lengthsq(fromEnemy);
                if (distSq > 1f && distSq < 32f * 32f)
                {
                    var dist = math.sqrt(distSq);
                    var rangeW = math.saturate((32f - dist) / 14f);
                    var enemyFwd = new float2(-math.sin(enemyYaw), math.cos(enemyYaw));
                    var noseAng = math.acos(math.clamp(math.dot(fromEnemy / dist, enemyFwd), -1f, 1f));
                    if (noseAng < 1.0f && HasClearLos(current.pos, ePos, in input, stepTime))
                    {
                        var z = noseAng / 0.55f;
                        costDelta += payoffScale * 0.14f * exposureScale * rangeW * math.exp(-0.5f * z * z);
                    }
                }
            }

            // 6. Contact keystone strike payoff (e.g. RamDash) with speed-clamped swept segment check and post-hit brake.
            if (hasEnemy && pack.keystone.active != 0 && pack.keystone.seeksContact != 0 && rs.keystoneActive > 0f && rs.contactScored == 0)
            {
                var stepVel = current.vel + velDelta;
                var speedCap = stepDynamics.maxSpeed;
                if (speedCap > 0f && math.lengthsq(stepVel) > speedCap * speedCap)
                    stepVel = math.normalize(stepVel) * speedCap;
                var seg = stepVel * windowDt;
                var segLenSq = math.lengthsq(seg);
                var segT = segLenSq > 1e-4f ? math.saturate(math.dot(ePos - current.pos, seg) / segLenSq) : 0f;
                var sweptClosest = current.pos + seg * segT;
                var contactDist = math.distance(sweptClosest, ePos);
                var hitDist = baseDynamics.shipRadius + math.max(pack.targetRadius, 1.2f);
                if (contactDist <= hitDist)
                {
                    var losOk = pack.keystone.needsLos == 0 || HasClearLos(current.pos, ePos, in input, stepTime);
                    if (losOk)
                    {
                        if (evaluateCosts)
                            costDelta -= burstScale * (pack.keystone.damage / DamageNorm) * 6.5f;
                        rs.contactScored = 1;
                        rs.keystoneActive = 0f;
                        var dir = math.lengthsq(rs.launchDir) > 0.25f ? rs.launchDir : nose;
                        var fwdSpeed = math.max(0f, math.dot(current.vel, dir));
                        velDelta -= dir * (fwdSpeed * 0.65f);
                    }
                }
            }

            // 7. Armed tactical hazard intersection reward (live friendly mines/grenades + virtual dropped hazard).
            if (evaluateCosts && hasEnemy)
            {
                for (var h = 0; h < pack.hazardCount; h++)
                {
                    var bit = (byte)(1 << h);
                    if ((rs.liveHazardMask & bit) != 0) continue;
                    var armLeft = h == 0 ? rs.liveHazardArm0 : h == 1 ? rs.liveHazardArm1 : h == 2 ? rs.liveHazardArm2 : rs.liveHazardArm3;
                    if (armLeft > 0f) continue;

                    var haz = pack.GetHazard(h);
                    var d = math.distance(ePos, haz.position);
                    var trigR = haz.triggerRadius > 0f ? haz.triggerRadius : math.max(haz.radius, 2f);
                    if (d <= trigR)
                    {
                        costDelta -= payoffScale * (haz.value / DamageNorm) * 2.6f;
                        rs.liveHazardMask |= bit;
                    }
                    else if (d <= trigR * 2.6f)
                    {
                        var prox = math.saturate(1f - (d - trigR) / (trigR * 1.6f));
                        costDelta -= payoffScale * (haz.value / DamageNorm) * 0.30f * prox * prox;
                    }
                }

                if (rs.droppedHazard != 0 && rs.droppedHazardHit == 0 && rs.droppedHazardArming <= 0f)
                {
                    var d = math.distance(ePos, rs.droppedHazardPos);
                    var trigR = rs.droppedHazardTriggerRadius;
                    if (d <= trigR)
                    {
                        costDelta -= payoffScale * (rs.droppedHazardValue / DamageNorm) * 2.6f;
                        rs.droppedHazardHit = 1;
                    }
                    else if (d <= trigR * 2.6f)
                    {
                        var prox = math.saturate(1f - (d - trigR) / (trigR * 1.6f));
                        costDelta -= payoffScale * (rs.droppedHazardValue / DamageNorm) * 0.30f * prox * prox;
                    }
                }
            }

            // 8. Heat recovery when idle and coolDownDelay elapsed (full lockout clears at 0; vent latch clears at ventTo).
            if (!firingPrimaryThisStep && pack.primary.resourceKind == ResourceKind.Heat
                && rs.primaryCoolDelay <= 0f && pack.primary.recoveryPerSec > 0f)
            {
                rs.primaryStress = math.max(0f, rs.primaryStress - pack.primary.recoveryPerSec * stepDt);
                if (rs.primaryStress <= 0.001f) rs.primaryOverheated = 0;
                if (rs.primaryVenting != 0 && pack.primary.usesVenting != 0 && rs.primaryStress <= pack.primary.ventTo + 0.001f)
                    rs.primaryVenting = 0;
            }

            // 9. What the standard MPC stage cost reads from this step's actuator state.
            stage = new Cost.StageEffects
            {
                exposureScale = exposureScale,
                primaryStress = rs.primaryStress,
                primaryAmmo = rs.primaryAmmo,
                primaryOverheated = rs.primaryOverheated != 0 || rs.primaryVenting != 0,
                concealed = rs.concealed != 0,
                exemptEnemyCollision = exemptEnemyCollision,
            };

            if (rs.keystoneActive > 0f)
            {
                rs.keystoneActive = math.max(0f, rs.keystoneActive - stepDt);
                if (rs.keystoneActive <= 0f) rs.concealed = 0;
            }

            // 10. Integrate next state cleanly (single clamp on velocity, position advances by clamped velocity).
            nextState = Model.Step(current, appliedControl, stepDynamics, stepDt, externalAccel);
            if (math.lengthsq(velDelta) > 1e-6f)
            {
                var boosted = nextState.vel + velDelta;
                var cap = stepDynamics.maxSpeed;
                var capSq = cap * cap;
                if (capSq > 0f && math.lengthsq(boosted) > capSq)
                    boosted = math.normalize(boosted) * cap;
                var clampedDelta = boosted - nextState.vel;
                nextState.vel = boosted;
                nextState.pos += clampedDelta * stepDt;
            }

            // 11. Advance closed-loop enemy pursuit estimate for the next step.
            if (hasEnemy)
                StepEnemyPursuit(ref rs.pursuitPos, ref rs.pursuitVel, current.pos, stepDt,
                    rs.concealed != 0 || rs.enemyEnginesOut > 0f);
            rs.enemyEnginesOut = math.max(0f, rs.enemyEnginesOut - stepDt);

            return costDelta;
        }

        private static void DropCharge(ref RolloutState rs)
        {
            rs.primaryCharging = 0;
            rs.primaryCharge = 0f;
            rs.primaryFeasibleStep = -1;
            rs.primaryStartStep = -1;
        }

        // The beam needs more clearance than the gunner's line of sight.
        private static bool ChargeCanStart(in ActuatorSpec spec, float2 selfPos, float2 nose, float2 targetPos,
            in CostInput input, float stepTime)
        {
            var toTarget = targetPos - selfPos;
            var distSq = math.lengthsq(toTarget);
            if (distSq > spec.maxRange * spec.maxRange) return false;
            if (AimError(nose, toTarget, distSq) > spec.halfConeRad) return false;
            return spec.needsLos == 0 || !TryFindBlocker(selfPos, targetPos, in input, spec.beamRadius, out _, stepTime);
        }

        // Mirrors Railguns.HoldTrigger mid-charge.
        private static bool ChargeHolds(in ActuatorSpec spec, float charge, float2 selfPos, float2 nose, float2 targetPos,
            in CostInput input, float stepTime)
        {
            var toTarget = targetPos - selfPos;
            var distSq = math.lengthsq(toTarget);
            if (distSq > spec.maxRange * spec.maxRange) return false;
            if (charge >= spec.commitPoint) return true;
            if (AimError(nose, toTarget, distSq) > spec.breakAngleRad) return false;
            return spec.needsLos == 0 || HasClearLos(selfPos, targetPos, in input, stepTime);
        }

        private static float AimError(float2 nose, float2 toTarget, float distSq) =>
            distSq > 1e-4f ? math.acos(math.clamp(math.dot(nose, toTarget * math.rsqrt(distSq)), -1f, 1f)) : 0f;

        private static void AdvanceHazardExpiry(ref float expiry, float stepDt, byte bit, ref byte mask)
        {
            if (expiry <= 0f) return;
            expiry -= stepDt;
            if (expiry <= 0f)
            {
                expiry = 0f;
                mask |= bit;
            }
        }

        public static byte PackStep0Mask(in RolloutState rs, in ActuatorPack pack)
        {
            byte mask = 0;
            var primaryOk = rs.step0PrimaryIntent != 0
                && (pack.primary.chargeTime <= 0f || rs.pendingChargeFired != 0 || CommittedToLiveCharge(in pack));
            if (primaryOk) mask |= CandidateAction.Step0PrimaryBit;
            if (rs.step0SecondaryIntent != 0) mask |= CandidateAction.Step0SecondaryBit;
            if (rs.step0KeystoneIntent != 0) mask |= CandidateAction.Step0KeystoneBit;
            return mask;
        }

        internal static float PrimaryResourceThreshold(in ActuatorSpec spec, float stress, int ammo, in Config cfg)
        {
            return spec.resourceKind switch
            {
                ResourceKind.Magazine => cfg.actuatorShadowBase * 0.5f,
                ResourceKind.PerRound or ResourceKind.Sequential => ammo <= 1
                    ? cfg.actuatorShadowBase + cfg.actuatorShadowScale * 0.45f
                    : cfg.actuatorShadowBase,
                ResourceKind.Heat => ShadowPrice(stress, in cfg),
                _ => cfg.actuatorShadowBase,
            };
        }

        private static float SecondaryResourceThreshold(int ammo, in Config cfg)
        {
            return ammo <= 1 ? cfg.actuatorShadowBase + cfg.actuatorShadowScale * 0.40f : cfg.actuatorShadowBase;
        }

        private static float CloakBreakGate(in ActuatorSpec spec, bool concealed, float cloakLeft, float resourceThreshold)
        {
            return concealed && spec.breaksConcealment != 0 && cloakLeft > 0.45f
                ? math.max(resourceThreshold, 0.52f)
                : resourceThreshold;
        }

        /// <summary>Dimensionless [0..1] hit-probability threshold for heat conservation.</summary>
        internal static float ShadowPrice(float stress, in Config cfg)
        {
            var s = math.saturate(stress);
            return cfg.actuatorShadowBase + cfg.actuatorShadowScale * math.pow(s, 2.5f);
        }

        internal static float EvaluateHitProbability(in ActuatorSpec spec, float2 selfPos, float selfYaw,
            float2 enemyPos, float2 enemyVel, float targetRadius, in CostInput input,
            int step, float stepTime, out bool losClear)
        {
            losClear = false;
            var toEnemy = enemyPos - selfPos;
            var distSq = math.lengthsq(toEnemy);
            if (distSq < 1e-4f) return 0f;
            var dist = math.sqrt(distSq);
            if (dist < spec.minRange || dist > spec.maxRange) return 0f;

            if (spec.needsLos != 0 && TryFindBlocker(selfPos, enemyPos, in input, spec.beamRadius, out _, stepTime))
                return 0f;
            losClear = true;

            var tof = spec.projectileSpeed > 0f ? dist / spec.projectileSpeed : 0f;
            var leadPos = enemyPos + enemyVel * tof;
            var toLead = leadPos - selfPos;
            var leadLenSq = math.lengthsq(toLead);
            var aimDir = leadLenSq > 1e-4f ? toLead * math.rsqrt(leadLenSq) : toEnemy / dist;

            var nose = new float2(-math.sin(selfYaw), math.cos(selfYaw));
            var aimAng = math.acos(math.clamp(math.dot(nose, aimDir), -1f, 1f));
            var cone = math.max(spec.halfConeRad, 0.12f) + (step > 0 ? 0.42f : 0.18f);
            if (aimAng > cone * 2.2f) return 0f;
            var zAim = aimAng / cone;
            var aimFactor = math.exp(-0.5f * zAim * zAim);

            var tofFactor = 1f / (1f + tof * 0.65f);
            var spreadFactor = spec.spreadRad > 1e-3f
                ? math.saturate((2f * math.max(targetRadius, 1.2f)) / math.max(dist * spec.spreadRad, 1e-3f))
                : 1f;
            var conf = input.actuators.fireConfidence > 0f ? math.saturate(input.actuators.fireConfidence) : 1f;

            return aimFactor * tofFactor * spreadFactor * conf;
        }

        internal static bool HasClearLos(float2 from, float2 to, in CostInput input, float stepTime = 0f)
        {
            if (input.obstacles.IsCreated && input.obstacleCount > 0)
                return HasClearLos(from, to, input.obstacles, input.obstacleCount, stepTime);
            return HasClearLos(from, to, input.coverAsteroids, input.coverAsteroidCount, stepTime);
        }

        internal static bool HasClearLos(float2 from, float2 to, NativeArray<ObstacleData> asteroids,
            int count, float stepTime = 0f) =>
            FirstBlocker(from, to, asteroids, count, stepTime) < 0;

        internal static bool TryFindBlocker(float2 from, float2 to, in CostInput input, float extraClearance, out ObstacleData blocker, float stepTime = 0f)
        {
            var scanned = input.obstacles.IsCreated && input.obstacleCount > 0;
            var rocks = scanned ? input.obstacles : input.coverAsteroids;
            var index = FirstBlocker(from, to, rocks, scanned ? input.obstacleCount : input.coverAsteroidCount, stepTime, extraClearance);
            blocker = index >= 0 ? rocks[index] : default;
            blocker.position += blocker.velocity * stepTime;
            return index >= 0;
        }

        private static bool CanCloakForCharge(in State current, float2 enemy, in ActuatorPack pack,
            in Dynamics dynamics, in CostInput input, float stepTime)
        {
            if (!TryFindBlocker(current.pos, enemy, in input, 0f, out var rock, stepTime)) return true;
            var left = RockEdgePeekPoint(current.pos, enemy, in rock, -1f, 0f) - current.pos;
            var right = RockEdgePeekPoint(current.pos, enemy, in rock, 1f, 0f) - current.pos;
            var toEdge = math.lengthsq(left) < math.lengthsq(right) ? left : right;
            var accel = dynamics.maxStrafeAcc / dynamics.mass;
            var brakingTime = math.abs(math.dot(current.vel, math.normalizesafe(toEdge))) / math.max(accel, 1e-4f);
            var slack = math.max(0f, pack.keystone.activeTime - pack.primary.chargeTime - brakingTime);
            var reach = 0.5f * accel * slack * slack;
            return math.lengthsq(toEdge) <= reach * reach;
        }

        internal static float2 RockEdgePeekPoint(float2 self, float2 enemy, in ObstacleData rock, float side, float margin)
        {
            var toRock = rock.position - enemy;
            var rockDist = math.max(math.length(toRock), 1e-3f);
            var halfAngle = side * math.asin(math.min((rock.radius + LosClearance) / rockDist, 0.99f));
            math.sincos(halfAngle, out var sin, out var cos);
            var axis = toRock / rockDist;
            var graze = new float2(axis.x * cos - axis.y * sin, axis.x * sin + axis.y * cos);
            var outward = side * new float2(-graze.y, graze.x);
            return enemy + graze * math.dot(self - enemy, graze) + outward * margin;
        }

        private static int FirstBlocker(float2 from, float2 to, NativeArray<ObstacleData> asteroids, int count,
            float stepTime, float extraClearance = 0f)
        {
            if (count <= 0 || !asteroids.IsCreated) return -1;
            var seg = to - from;
            var lenSq = math.lengthsq(seg);
            if (lenSq < 1e-4f) return -1;
            var invLenSq = 1f / lenSq;

            for (var i = 0; i < count; i++)
            {
                var obs = asteroids[i];
                if (obs.isAsteroid == 0) continue;
                var obsPos = obs.position + obs.velocity * stepTime;
                var t = math.saturate(math.dot(obsPos - from, seg) * invLenSq);
                var closest = from + seg * t;
                var r = obs.radius + LosClearance + extraClearance;
                if (math.distancesq(closest, obsPos) < r * r)
                    return i;
            }
            return -1;
        }

        /// <summary><paramref name="holdsCourse"/> keeps the enemy drifting straight: it cannot see this ship, or its engines are cut.</summary>
        internal static void StepEnemyPursuit(ref float2 ePos, ref float2 eVel, float2 selfPos,
            float stepDt, bool holdsCourse)
        {
            var speedSq = math.lengthsq(eVel);
            if (!holdsCourse && speedSq > MinPursuitSpeedSq)
            {
                var toSelf = selfPos - ePos;
                var distSq = math.lengthsq(toSelf);
                if (distSq > 1f)
                {
                    var speed = math.sqrt(speedSq);
                    var velDir = eVel / speed;
                    var selfDir = toSelf * math.rsqrt(distSq);
                    var closing = math.dot(velDir, selfDir);
                    if (closing > PursuitClosingThreshold)
                    {
                        var blend = math.saturate(PursuitTurnRate * stepDt * (closing - PursuitClosingThreshold) / (1f - PursuitClosingThreshold));
                        var desiredDir = math.normalizesafe(math.lerp(velDir, selfDir, blend), velDir);
                        eVel = desiredDir * speed;
                    }
                }
            }
            ePos += eVel * stepDt;
        }
    }
}
