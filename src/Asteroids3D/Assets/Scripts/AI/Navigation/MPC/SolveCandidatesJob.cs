using AI.Navigation.Aim;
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
    /// live <see cref="AimServo"/> yaw law inside rollouts when the servo owns yaw (10D search).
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
            var coupled = cfg.wActuatorPayoff > 0f && costInput.actuators.AnyActive;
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
            var escapeVariant = 0;
            if (isCloud && !isAutopilotCloud)
            {
                escapeVariant = threatBoost
                    ? cloudIdx % 5
                    : (cloudIdx - cloudAutopilotCount) % 3;
            }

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
            var current = initialState;
            var prevU = lastControl;
            var stepTime = 0f;

            var hasEnemy = !math.isnan(costInput.enemyYaw);
            var blockedBehindRock = coupled && hasEnemy
                && !Actuators.HasClearLos(initialState.pos, costInput.enemyPos, in costInput);
            var action = coupled
                ? Actuators.SampleCandidateAction(candidateIndex, horizon, in warmStartAction, in costInput.actuators,
                    isIncumbent, isProposal, isKeystoneCommitProposal, isKeystoneHoldProposal, isHazardDropProposal, ref rng)
                : default;
            var actState = coupled
                ? Actuators.InitRollout(in costInput.actuators, costInput.enemyPos, costInput.enemyVel)
                : default;

            for (var j = 0; j < horizon; j++)
            {
                var stepDt = cfg.StepDt(j);
                Control u;

                if (isIncumbent)
                {
                    u = warmStart[j];
                }
                else if (isProposal)
                {
                    u = ComputeProposalStep(candidateIndex, j, stepDt, current, brakeThrust, brakeStrafe, blockedBehindRock,
                        ref propYaw, ref propYawRate, maxRate, torqueScale, angDrag);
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
                    Control baseU;
                    if (!isCloud)
                    {
                        baseU = warmStart[j];
                    }
                    else if (isAutopilotCloud)
                    {
                        baseU = ComputeAutopilotControl(current, j, stepTime);
                    }
                    else
                    {
                        baseU = ComputeEscapeBase(escapeVariant, brakeThrust, brakeStrafe);
                    }

                    u = new Control
                    {
                        thrust = math.clamp(baseU.thrust + noise.x, -1f, 1f),
                        strafe = math.clamp(baseU.strafe + noise.y, -1f, 1f),
                        yawTorque = math.clamp(baseU.yawTorque + noise.z, -1f, 1f),
                    };
                }

                // Match the live servo when it owns yaw (coupled path applies AimServo inside StepTransition with live stepDynamics).
                if (!coupled && costInput.aimReference.live)
                {
                    var aimHeading = costInput.aimReference.heading + costInput.aimReference.rate * stepTime;
                    u.yawTorque = AimServo.YawTorque(current.yaw, current.yawRate,
                        aimHeading, costInput.aimReference.rate, in dynamics,
                        cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
                }

                if (coupled)
                {
                    candidates[offset + j] = u;
                    totalCost += Actuators.StepTransition(ref actState, in action, in costInput.actuators,
                        in current, in u, in prevU, in dynamics, in costInput, in cfg, j, stepTime, stepDt, hasEnemy,
                        out var next, out var applied);
                    current = next;
                    prevU = applied;
                }
                else
                {
                    candidates[offset + j] = u;
                    totalCost += Cost.Evaluate(current, u, prevU, costInput, cfg, j, stepTime);
                    current = Model.Step(current, u, cfg, dynamics, stepDt);
                    prevU = u;
                }
                stepTime += stepDt;
            }

            if (coupled)
            {
                action.step0Mask = Actuators.PackStep0Mask(in actState, in costInput.actuators);
                candidateActions[candidateIndex] = action;
            }
            costs[candidateIndex] = totalCost;
        }

        private Control ComputeProposalStep(int candidateIndex, int step, float stepDt, State current,
            float brakeThrust, float brakeStrafe, bool blockedBehindRock,
            ref float yaw, ref float yawRate, float maxRate, float torqueScale, float angDrag)
        {
            if (candidateIndex == 1)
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

                return new Control
                {
                    thrust = thrustCmd,
                    strafe = 0f,
                    yawTorque = yawCmd,
                };
            }

            if (candidateIndex == 2)
            {
                return new Control
                {
                    thrust = brakeThrust,
                    strafe = brakeStrafe,
                    yawTorque = 0f,
                };
            }

            if (blockedBehindRock)
            {
                var side = candidateIndex == 3 ? -1f : 1f;
                var sin = math.sin(current.yaw);
                var cos = math.cos(current.yaw);
                var right = new float2(cos, sin);
                var latVel = math.dot(current.vel, right);
                // Peek out past the rock rim for the first ~0.8s, then brake smoothly on the rim while keeping nose on target.
                var strafeCmd = step < 7 ? side : math.clamp(-latVel * 0.16f, -1f, 1f);
                var toEnemy = costInput.enemyPos - current.pos;
                var aimYaw = math.lengthsq(toEnemy) > 1e-4f ? math.atan2(-toEnemy.x, toEnemy.y) : current.yaw;
                var yawCmd = AimServo.YawTorque(current.yaw, current.yawRate, aimYaw, 0f, in dynamics,
                    cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
                return new Control
                {
                    thrust = 0f,
                    strafe = strafeCmd,
                    yawTorque = yawCmd,
                };
            }

            return new Control
            {
                thrust = 0.5f,
                strafe = candidateIndex == 3 ? -1f : 1f,
                yawTorque = 0f,
            };
        }

        private static Control ComputeEscapeBase(int variant, float brakeThrust, float brakeStrafe)
        {
            switch (variant)
            {
                case 0: return new Control { thrust = brakeThrust, strafe = brakeStrafe, yawTorque = 0f };
                case 1: return new Control { thrust = 0.5f, strafe = -1f, yawTorque = 0f };
                case 2: return new Control { thrust = 0.5f, strafe = 1f, yawTorque = 0f };
                case 3: return new Control { thrust = -0.5f, strafe = -1f, yawTorque = 0f };
                default: return new Control { thrust = -0.5f, strafe = 1f, yawTorque = 0f };
            }
        }

        private Control ComputeContactInterceptControl(State s, int step, float stepTime)
        {
            var ctx = Cost.EvalContext.Create(s, costInput, cfg, step, stepTime);
            var toEnemy = ctx.enemyPos + ctx.enemyVel * 0.35f - s.pos;
            var desiredYaw = math.lengthsq(toEnemy) > 1e-4f ? math.atan2(-toEnemy.x, toEnemy.y) : s.yaw;
            var yawTorque = AimServo.YawTorque(s.yaw, s.yawRate, desiredYaw, 0f, in dynamics,
                cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
            var align = math.cos(Cost.WrapRadians(desiredYaw - s.yaw));
            return new Control
            {
                thrust = align > 0.7f ? 1f : 0f,
                strafe = 0f,
                yawTorque = yawTorque,
            };
        }

        private Control ComputeAutopilotControl(State s, int step, float stepTime)
        {
            var ctx = Cost.EvalContext.Create(s, costInput, cfg, step, stepTime);
            var maxSpeed = dynamics.maxSpeed > 0f ? dynamics.maxSpeed : 20f;
            var mass = math.max(dynamics.mass, 1e-4f);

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
                    if (ctx.posWeightScale < 0f)
                    {
                        vDes = -dir * maxSpeed;
                    }
                    else
                    {
                        var radialErr = dist - ctx.posSetpoint;
                        var brakeAccel = math.max(dynamics.minStrafeAcc / mass, 1f);
                        var speed = math.min(math.sqrt(2f * brakeAccel * math.abs(radialErr)), maxSpeed);
                        vDes = dir * (math.sign(radialErr) * speed);
                    }
                }
            }
            else if (cfg.wSquadRing > 0f && ctx.hasEnemy)
            {
                var toEnemy = ctx.enemyPos - s.pos;
                var dist = math.length(toEnemy);
                if (dist > 1e-3f)
                {
                    var dir = toEnemy / dist;
                    var ringR = Cost.EffectiveSquadRingRadius(in cfg, in costInput.actuators);
                    var radialErr = dist - ringR;
                    var brakeAccel = math.max(dynamics.minStrafeAcc / mass, 1f);
                    var speed = math.min(math.sqrt(2f * brakeAccel * math.abs(radialErr)), maxSpeed);
                    vDes = ctx.enemyVel + dir * (math.sign(radialErr) * speed);
                    if (cfg.wSquadOrbit > 0f && cfg.squadOrbitSpeed > 0f)
                    {
                        var tHat = new float2(dir.y, -dir.x);
                        var sign = math.dot(s.vel - ctx.enemyVel, tHat) >= 0f ? 1f : -1f;
                        vDes += tHat * (sign * cfg.squadOrbitSpeed);
                    }
                }
            }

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

            var yawTorque = 0f;
            if (!costInput.aimReference.live)
            {
                var desiredYaw = float.NaN;
                if (cfg.wFacingPrior > 0f && ctx.facingWeightScale * cfg.wFacing < cfg.wFacingPrior && math.lengthsq(vDes) > 4f)
                    desiredYaw = math.atan2(-vDes.x, vDes.y);
                else if (!math.isnan(ctx.facingTarget) && ctx.facingWeightScale > 0f)
                    desiredYaw = ctx.facingTarget;

                if (!math.isnan(desiredYaw))
                    yawTorque = AimServo.YawTorque(s.yaw, s.yawRate, desiredYaw, 0f, in dynamics,
                        cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
            }

            return new Control
            {
                thrust = thrust,
                strafe = strafe,
                yawTorque = yawTorque,
            };
        }

        // Hashes the solve seed with the candidate index into a scattered nonzero seed (Unity.Mathematics.Random rejects a zero seed). Inline, not SeedScope, to keep the Burst solver decoupled from the command layer.
        internal static uint CandidateSeed(uint solveSeed, uint candidateIndex)
        {
            var h = solveSeed * 2654435761u;
            h = (h ^ candidateIndex) * 2654435761u;
            h ^= h >> 15;
            return h == 0u ? 1u : h;
        }

        internal static float3 NextGaussian3(ref Unity.Mathematics.Random rng)
        {
            return new float3(NextGaussian(ref rng), NextGaussian(ref rng), NextGaussian(ref rng));
        }

        private static float NextGaussian(ref Unity.Mathematics.Random rng)
        {
            var u1 = 1f - rng.NextFloat();
            var u2 = 1f - rng.NextFloat();
            return math.sqrt(-2f * math.log(u1)) * math.sin(2f * math.PI * u2);
        }
    }
}
