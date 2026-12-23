using Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>
    /// Fused Burst candidate generation and rollout evaluation: runs incumbent, deterministic proposals,
    /// warm-start exploration, and hybrid noisy autopilot/escape clouds in one parallel job, applying the
    /// live <see cref="YawServo"/> yaw law inside rollouts when the servo owns yaw (10D search).
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct SolveCandidatesJob : IJobParallelFor
    {
        private const float CloudMaxStd = 0.50f;
        private const float AutopilotResponseTau = 0.12f;

        public const int ProposalCount = 4;

        [ReadOnly] public NativeArray<Control> warmStart;
        [NativeDisableParallelForRestriction]
        public NativeArray<Control> candidates;
        public NativeArray<float> costs;
        public NativeArray<CandidateAction> candidateActions;
        public CandidateAction warmStartAction;

        [ReadOnly] public CostInput costInput;
        public State initialState;
        public Config cfg;
        public Dynamics dynamics;
        public Control lastControl;

        public float noiseStd;
        public int noiseKnots;
        public uint rngSeed;
        public int sampleCount;

        public bool useProposals;
        public bool threatBoost;
        public float proposalYaw;
        public bool proposalTurnOnly;

        public void Execute(int candidateIndex)
        {
            var horizon = cfg.horizon;
            var offset = candidateIndex * horizon;

            var firstNoisy = useProposals ? ProposalCount + 1 : 1;
            var noisyCount = math.max(0, sampleCount - firstNoisy);
            var cloudBudget = useProposals && noisyCount >= 12 ? math.min(36, noisyCount / 3) : 0;
            var cloudStart = sampleCount - cloudBudget;

            var isIncumbent = candidateIndex == 0;
            var isProposal = useProposals && candidateIndex >= 1 && candidateIndex <= ProposalCount;
            var coupled = Rollout.Coupled(in cfg, in costInput.actuators);
            var hasReadyKeystone = coupled && costInput.actuators.keystone.active != 0 && costInput.actuators.keystone.canTriggerNow != 0;
            var hasReadyHazard = coupled && costInput.actuators.secondary.active != 0
                && costInput.actuators.secondary.dropsHazard != 0 && costInput.actuators.secondary.canTriggerNow != 0;
            var isKeystoneCommitProposal = hasReadyKeystone && useProposals && sampleCount >= firstNoisy + 4 && candidateIndex == firstNoisy;
            var isKeystoneHoldProposal = hasReadyKeystone && useProposals && sampleCount >= firstNoisy + 4 && candidateIndex == firstNoisy + 1;
            var isHazardDropProposal = hasReadyHazard && useProposals && sampleCount >= firstNoisy + 5 && candidateIndex == firstNoisy + 2;
            var isStructuredHybrid = isKeystoneCommitProposal || isKeystoneHoldProposal || isHazardDropProposal;
            var isCloud = !isIncumbent && !isProposal && !isStructuredHybrid && candidateIndex >= cloudStart;

            var cloudAutopilotCount = (cloudBudget * 2) / 3;
            var cloudIdx = candidateIndex - cloudStart;
            var isAutopilotCloud = isCloud && !threatBoost && cloudIdx < cloudAutopilotCount;
            var escapeVariant = threatBoost ? cloudIdx % 5 : (cloudIdx - cloudAutopilotCount) % 3;

            var initSin = math.sin(initialState.yaw);
            var initCos = math.cos(initialState.yaw);
            var initFwd = new float2(-initSin, initCos);
            var initRight = new float2(initCos, initSin);
            var brakeThrust = math.clamp(-math.dot(initialState.vel, initFwd) * 0.35f, -1f, 1f);
            var brakeStrafe = math.clamp(-math.dot(initialState.vel, initRight) * 0.35f, -1f, 1f);

            var useNoise = !isIncumbent && !isProposal;
            var rng = useNoise
                ? new Unity.Mathematics.Random(CandidateSeed(rngSeed, (uint)candidateIndex))
                : default;
            var knots = math.max(2, noiseKnots);
            var knotScale = (knots - 1) / (float)math.max(1, horizon - 1);
            var prevKnot = useNoise ? NextGaussian3(ref rng) : float3.zero;
            var nextKnot = useNoise ? NextGaussian3(ref rng) : float3.zero;
            var segment = 0;
            var sampleStd = isCloud ? math.min(noiseStd, CloudMaxStd) : noiseStd;

            var propYaw = initialState.yaw;
            var propYawRate = initialState.yawRate;
            var maxRate = math.max(dynamics.maxYawRate, 0.5f);
            var inertia = math.max(dynamics.yawInertia, 1e-4f);
            var torqueScale = dynamics.yawTorque > 0f ? dynamics.yawTorque / inertia : maxRate * 4f;
            var angDrag = math.max(dynamics.angularDrag, 0f);

            var totalCost = 0f;

            var hasEnemy = !math.isnan(costInput.enemyYaw);
            var rock = default(ObstacleData);
            var isRockPeek = isProposal && candidateIndex >= 3 && coupled && hasEnemy
                && Actuators.TryFindBlocker(initialState.pos, costInput.enemyPos, in costInput, dynamics.shipRadius, out rock);
            var peekGoal = float2.zero;
            var shelterGoal = float2.zero;
            if (isRockPeek)
            {
                var approach = initialState.pos;
                var stealth = costInput.actuators.keystone;
                if (stealth.active != 0 && stealth.exposureScale < 0.05f
                    && (stealth.canTriggerNow != 0 || stealth.isActiveNow != 0) && cfg.wSquadRing > 0f)
                {
                    var ring = Cost.EffectiveSquadRingRadius(in cfg, in costInput.actuators, concealed: true,
                        ringScale: costInput.sentence.squadMod.EffectiveRingScale);
                    var toSelf = initialState.pos - costInput.enemyPos;
                    approach = costInput.enemyPos + math.normalizesafe(toSelf) * math.min(math.length(toSelf), ring);
                }
                var shotBlocker = rock;
                shotBlocker.radius += costInput.actuators.primary.beamRadius;
                peekGoal = Actuators.RockEdgePeekPoint(approach, costInput.enemyPos, shotBlocker, candidateIndex == 3 ? -1f : 1f,
                    dynamics.shipRadius);
                shelterGoal = rock.position + math.normalizesafe(rock.position - costInput.enemyPos)
                    * math.distance(initialState.pos, rock.position);
            }
            var action = coupled
                ? Actuators.SampleCandidateAction(horizon, in warmStartAction, in costInput.actuators,
                    isIncumbent, isProposal || isStructuredHybrid, isRockPeek, isKeystoneCommitProposal, isHazardDropProposal, ref rng)
                : default;
            var rollout = new Rollout(initialState, lastControl, in action, in costInput, in cfg);

            for (var j = 0; j < horizon; j++)
            {
                var stepDt = cfg.StepDt(j);
                var current = rollout.state;
                var stepTime = rollout.Time;
                Control u;

                if (isIncumbent)
                {
                    u = warmStart[j];
                }
                else if (isRockPeek)
                {
                    u = ComputeRockPeekControl(current, rollout.ChargeFired ? shelterGoal : peekGoal, stepDt, stepTime);
                }
                else if (isProposal)
                {
                    u = candidateIndex == 1
                        ? ComputeTurnStep(stepDt, ref propYaw, ref propYawRate, maxRate, torqueScale, angDrag)
                        : ComputeEscapeBase(candidateIndex - 2, brakeThrust, brakeStrafe);
                }
                else if (isStructuredHybrid)
                {
                    if ((isKeystoneCommitProposal || isKeystoneHoldProposal) && costInput.actuators.keystone.seeksContact != 0 && hasEnemy)
                        u = ComputeContactInterceptControl(current, j, stepTime);
                    else
                        u = ComputeAutopilotControl(current, j, stepTime);
                }
                else
                {
                    var knotPos = j * knotScale;
                    var seg = math.min((int)knotPos, knots - 2);
                    while (segment < seg)
                    {
                        prevKnot = nextKnot;
                        nextKnot = NextGaussian3(ref rng);
                        segment++;
                    }

                    var noise = math.lerp(prevKnot, nextKnot, knotPos - segment) * sampleStd;
                    var baseU = !isCloud ? warmStart[j]
                        : isAutopilotCloud ? ComputeAutopilotControl(current, j, stepTime)
                        : ComputeEscapeBase(escapeVariant, brakeThrust, brakeStrafe);

                    u = new Control
                    {
                        thrust = math.clamp(baseU.thrust + noise.x, -1f, 1f),
                        strafe = math.clamp(baseU.strafe + noise.y, -1f, 1f),
                        yawTorque = math.clamp(baseU.yawTorque + noise.z, -1f, 1f),
                    };
                }

                totalCost += rollout.Step(ref u, j, in costInput, in cfg, in dynamics);
                candidates[offset + j] = u;
            }

            if (coupled)
            {
                action.step0Mask = rollout.Step0Mask(in costInput.actuators);
                candidateActions[candidateIndex] = action;
            }
            costs[candidateIndex] = totalCost;
        }

        private Control ComputeTurnStep(float stepDt, ref float yaw, ref float yawRate,
            float maxRate, float torqueScale, float angDrag)
        {
            if (math.isnan(proposalYaw)) return default;

            var dt = math.max(stepDt, 0.02f);
            var err = Cost.WrapRadians(proposalYaw - yaw);
            var desiredRate = math.clamp(err * 3.5f, -maxRate, maxRate);
            var yawCmd = math.clamp((desiredRate - yawRate) / math.max(torqueScale * dt, 0.25f)
                + (angDrag * desiredRate) / math.max(torqueScale, 1e-4f), -1f, 1f);
            var absErr = math.abs(err);
            var thrustCmd = proposalTurnOnly ? 0f : (absErr < 1.05f ? 1f : (absErr > 2.2f ? -0.4f : 0f));

            var dragFactor = 1f / (1f + angDrag * dt);
            yawRate = math.clamp(yawRate * dragFactor + torqueScale * yawCmd * dt, -maxRate, maxRate);
            yaw = Cost.WrapRadians(yaw + yawRate * dt);

            return new Control { thrust = thrustCmd, yawTorque = yawCmd };
        }

        private Control ComputeRockPeekControl(State s, float2 goal, float stepDt, float stepTime)
        {
            var toGoal = goal - s.pos;
            var dist = math.length(toGoal);
            var vDes = float2.zero;
            if (dist > 1e-3f)
            {
                var brakeAccel = math.max(dynamics.minStrafeAcc / math.max(dynamics.mass, 1e-4f), 1f);
                vDes = toGoal / dist * math.sqrt(2f * brakeAccel * dist);
            }

            var u = TrackVelocity(s, vDes);
            var toEnemy = costInput.enemyPos + costInput.enemyVel * stepTime - s.pos;
            var relativeVel = costInput.enemyVel - s.vel;
            var rangeSq = math.lengthsq(toEnemy);
            var aimYaw = rangeSq > 1e-4f ? math.atan2(-toEnemy.x, toEnemy.y) : s.yaw;
            var aimRate = rangeSq > 1e-4f ? (toEnemy.x * relativeVel.y - toEnemy.y * relativeVel.x) / rangeSq : 0f;
            u.yawTorque = YawServo.YawTorque(s.yaw, s.yawRate, aimYaw, aimRate, in dynamics,
                cfg.aimServoAccelFraction, math.max(cfg.aimServoTau, 2f * stepDt), math.min(cfg.aimServoKp, 0.5f / stepDt));
            return u;
        }

        private static Control ComputeEscapeBase(int variant, float brakeThrust, float brakeStrafe)
        {
            switch (variant)
            {
                case 0: return new Control { thrust = brakeThrust, strafe = brakeStrafe };
                case 1: return new Control { thrust = 0.5f, strafe = -1f };
                case 2: return new Control { thrust = 0.5f, strafe = 1f };
                case 3: return new Control { thrust = -0.5f, strafe = -1f };
                default: return new Control { thrust = -0.5f, strafe = 1f };
            }
        }

        private Control ComputeContactInterceptControl(State s, int step, float stepTime)
        {
            var ctx = Cost.EvalContext.Create(s, costInput, cfg, step, stepTime);
            var toEnemy = ctx.enemyPos + ctx.enemyVel * 0.35f - s.pos;
            var desiredYaw = math.lengthsq(toEnemy) > 1e-4f ? math.atan2(-toEnemy.x, toEnemy.y) : s.yaw;
            var yawTorque = YawServo.YawTorque(s.yaw, s.yawRate, desiredYaw, 0f, in dynamics,
                cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
            var align = math.cos(Cost.WrapRadians(desiredYaw - s.yaw));
            return new Control { thrust = align > 0.7f ? 1f : 0f, yawTorque = yawTorque };
        }

        private Control ComputeAutopilotControl(State s, int step, float stepTime)
        {
            var ctx = Cost.EvalContext.Create(s, costInput, cfg, step, stepTime);
            var vDes = float2.zero;
            if (ctx.velTrackScale > 0f)
            {
                vDes = ctx.velocityRef;
            }
            else if (ctx.posWeightScale != 0f)
            {
                var toPoint = ctx.posPoint - s.pos;
                var dist = math.length(toPoint);
                if (dist > 1e-3f)
                {
                    var dir = toPoint / dist;
                    vDes = ctx.posWeightScale < 0f ? -dir * MaxSpeed : dir * BrakeableSpeed(dist - ctx.posSetpoint);
                }
            }
            else if (cfg.wSquadRing > 0f && ctx.hasEnemy)
            {
                var toEnemy = ctx.enemyPos - s.pos;
                var dist = math.length(toEnemy);
                if (dist > 1e-3f)
                {
                    var dir = toEnemy / dist;
                    var ringR = Cost.EffectiveSquadRingRadius(in cfg, in costInput.actuators,
                        ringScale: costInput.sentence.squadMod.EffectiveRingScale);
                    vDes = ctx.enemyVel + dir * BrakeableSpeed(dist - ringR);
                    var orbitSpeed = cfg.wSquadOrbit > 0f ? cfg.squadOrbitSpeed : 0f;
                    if (cfg.wMissileExposure > 0f && costInput.sentence.missileThreat > 0f)
                        orbitSpeed = math.max(orbitSpeed, cfg.missileCrossRate * dist);
                    if (orbitSpeed > 0f)
                    {
                        var tHat = new float2(dir.y, -dir.x);
                        var sign = math.dot(s.vel - ctx.enemyVel, tHat) >= 0f ? 1f : -1f;
                        vDes += tHat * (sign * orbitSpeed);
                    }
                }
            }

            var u = TrackVelocity(s, vDes);
            if (!costInput.aimReference.live)
            {
                var desiredYaw = float.NaN;
                // A held station faces its drift because it has no commanded velocity.
                var heading = math.lengthsq(vDes) > 4f ? vDes : s.vel;
                if (cfg.wFacingPrior > 0f && ctx.facingWeightScale * cfg.wFacing < cfg.wFacingPrior && math.lengthsq(heading) > 4f)
                    desiredYaw = math.atan2(-heading.x, heading.y);
                else if (!math.isnan(ctx.facingTarget) && ctx.facingWeightScale > 0f)
                    desiredYaw = ctx.facingTarget;

                if (!math.isnan(desiredYaw))
                    u.yawTorque = YawServo.YawTorque(s.yaw, s.yawRate, desiredYaw, 0f, in dynamics,
                        cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
            }

            return u;
        }

        private float MaxSpeed => dynamics.maxSpeed > 0f ? dynamics.maxSpeed : 20f;

        // Signed closing speed the ship can still brake from before the radial error reaches zero.
        private float BrakeableSpeed(float radialErr)
        {
            var brakeAccel = math.max(dynamics.minStrafeAcc / math.max(dynamics.mass, 1e-4f), 1f);
            return math.sign(radialErr) * math.min(math.sqrt(2f * brakeAccel * math.abs(radialErr)), MaxSpeed);
        }

        private Control TrackVelocity(State s, float2 vDes)
        {
            var maxSpeed = MaxSpeed;
            var mass = math.max(dynamics.mass, 1e-4f);
            var vLenSq = math.lengthsq(vDes);
            if (vLenSq > maxSpeed * maxSpeed)
                vDes *= maxSpeed / math.sqrt(vLenSq);

            var aDes = (vDes - s.vel) / AutopilotResponseTau + dynamics.linearDrag * s.vel;
            var sin = math.sin(s.yaw);
            var cos = math.cos(s.yaw);
            var fwd = new float2(-sin, cos);
            var right = new float2(cos, sin);
            var aFwd = math.dot(aDes, fwd);
            var aRight = math.dot(aDes, right);

            var fForce = aFwd >= 0f ? dynamics.forwardAcc : dynamics.reverseAcc;
            var thrust = fForce > 1e-4f ? math.clamp(aFwd * mass / fForce, -1f, 1f) : 0f;

            var speedPct = math.saturate(math.length(s.vel) / maxSpeed);
            var sForce = math.lerp(dynamics.maxStrafeAcc, dynamics.minStrafeAcc, speedPct);
            var strafe = sForce > 1e-4f ? math.clamp(aRight * mass / sForce, -1f, 1f) : 0f;

            return new Control { thrust = thrust, strafe = strafe };
        }

        // Hashes the solve seed with the candidate index into a scattered nonzero seed (Unity.Mathematics.Random rejects a zero seed). Inline, not SeedScope, to keep the Burst solver decoupled from the command layer.
        private static uint CandidateSeed(uint solveSeed, uint candidateIndex)
        {
            var h = solveSeed * 2654435761u;
            h = (h ^ candidateIndex) * 2654435761u;
            h ^= h >> 15;
            return h == 0u ? 1u : h;
        }

        private static float3 NextGaussian3(ref Unity.Mathematics.Random rng) =>
            new(NextGaussian(ref rng), NextGaussian(ref rng), NextGaussian(ref rng));

        private static float NextGaussian(ref Unity.Mathematics.Random rng)
        {
            var u1 = 1f - rng.NextFloat();
            var u2 = 1f - rng.NextFloat();
            return math.sqrt(-2f * math.log(u1)) * math.sin(2f * math.PI * u2);
        }
    }
}
