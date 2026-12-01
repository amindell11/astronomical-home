using Movement;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>Composes the fixed cost-term menu. Two axes meet here and nowhere else: the objective terms (<c>Terms/VelocityTrack</c>, <c>Terms/Facing</c>, <c>Terms/Position</c>, <c>Terms/Lane</c>) are parameterized per decision by the intent sentence and cross the pilot-decision seam, while the solver-owned terms (<c>Terms/Obstacles</c>, <c>Terms/Regularization</c>) are ship character read from <see cref="MpcSettings"/> and never do. Burst rules out a runtime-pluggable term list, so the menu is fixed and the sentence selects within it.</summary>
    public static partial class Cost
    {
        private const float TwoPi = 2f * math.PI;

        /// <summary>Per-step sentence resolution shared by Evaluate and EvaluateBreakdown; unarmed slots take the ×1 legacy path, keeping the default sentence bit-identical.</summary>
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        internal struct EvalContext
        {
            public float facingTarget;
            public float facingWeightScale;
            public float2 velocityRef;
            public float velTrackScale;
            public float2 posPoint;
            public float posSetpoint;
            public float posWeightScale;
            public float fieldScale;
            public float2 laneStart;
            public float2 laneEnd;
            public float laneWeightScale;
            public float2 enemyPos;
            public float2 enemyVel;
            public float enemyYaw;
            public bool hasEnemy;

            internal static EvalContext Create(State s, CostInput input, Config cfg, int step, float stepTime = -1f)
            {
                if (stepTime < 0f) stepTime = step * cfg.dt;
                var hasEnemy = !math.isnan(input.enemyYaw);

                var haveTrack = input.enemyStates.IsCreated && step < input.enemyStateCount;
                float2 enemyPos, enemyVel;
                float enemyYaw;
                if (haveTrack)
                {
                    var es = input.enemyStates[step];
                    enemyPos = es.pos;
                    enemyVel = es.vel;
                    enemyYaw = hasEnemy ? es.yaw : input.enemyYaw;
                }
                else
                {
                    enemyPos = input.enemyPos + input.enemyVel * stepTime;
                    enemyVel = input.enemyVel;
                    enemyYaw = hasEnemy ? input.enemyYaw + input.enemyYawRate * stepTime : input.enemyYaw;
                }

                var sentence = input.sentence;

                float facingTarget, facingWeightScale;
                if (sentence.aim.armed && input.aimReference.live)
                {
                    facingTarget = ReferenceHeadingAt(input.aimReference, stepTime);
                    facingWeightScale = sentence.aim.weight;
                }
                else if (sentence.aim.armed)
                {
                    // An AIM with no live referent collapses to NaN (FacingCost 0) — the priors carry delegation.
                    facingTarget = ResolveReferent(sentence.aim.referent, input, hasEnemy,
                        enemyPos, enemyVel, enemyYaw, stepTime, out var aimPos, out var aimVel, out _)
                        ? WrapRadians(AnchorYaw(s.pos, aimPos, aimVel, input.projectileSpeed) + sentence.aim.offsetRad)
                        : float.NaN;
                    facingWeightScale = sentence.aim.weight;
                }
                else
                {
                    facingTarget = cfg.facingTarget;
                    facingWeightScale = 1f;
                }

                float2 velocityRef;
                float velTrackScale;
                if (sentence.vel.armed)
                {
                    var hasVelReferent = ResolveReferent(sentence.vel.referent, input, hasEnemy,
                        enemyPos, enemyVel, enemyYaw, stepTime, out var velPos, out var velVel, out var velYaw);
                    velocityRef = hasVelReferent
                        ? sentence.vel.frame == ReferentFrame.Position
                            ? AnchoredVelocityRef(s.pos, velPos, velVel, sentence.vel.radialSpeed, sentence.vel.tangentialSpeed)
                            : FrameVelocityRef(velVel, FrameAngle(sentence.vel.frame, velYaw, velVel),
                                sentence.vel.radialSpeed, sentence.vel.tangentialSpeed)
                        : default;
                    velTrackScale = hasVelReferent ? sentence.vel.weight : 0f;
                }
                else if (!math.isnan(input.velocityReference.x))
                {
                    velocityRef = input.velocityReference;
                    velTrackScale = 1f;
                }
                else
                {
                    velocityRef = default;
                    velTrackScale = 0f;
                }

                float2 posPoint = default;
                var posSetpoint = 0f;
                var posWeightScale = 0f;
                if (sentence.pos.armed && ResolveReferent(sentence.pos.referent, input, hasEnemy,
                        enemyPos, enemyVel, enemyYaw, stepTime, out var posRefPos, out var posRefVel, out var posRefYaw))
                {
                    posPoint = posRefPos + sentence.pos.offsetR
                        * Direction(FrameAngle(sentence.pos.frame, posRefYaw, posRefVel) + sentence.pos.offsetThetaRad);
                    posSetpoint = sentence.pos.setpoint;
                    posWeightScale = sentence.pos.weight;
                }

                // LANE binds the enemy only (rocks have no facing): the segment rides the rolled enemy pose per step.
                float2 laneStart = default, laneEnd = default;
                var laneWeightScale = 0f;
                if (sentence.lane.armed && hasEnemy)
                {
                    laneStart = enemyPos;
                    laneEnd = enemyPos + cfg.laneRange * Direction(enemyYaw);
                    laneWeightScale = sentence.lane.weight;
                }

                return new EvalContext
                {
                    facingTarget = facingTarget,
                    facingWeightScale = facingWeightScale,
                    velocityRef = velocityRef,
                    velTrackScale = velTrackScale,
                    posPoint = posPoint,
                    posSetpoint = posSetpoint,
                    posWeightScale = posWeightScale,
                    fieldScale = sentence.field.armed ? sentence.field.weight : 1f,
                    laneStart = laneStart,
                    laneEnd = laneEnd,
                    laneWeightScale = laneWeightScale,
                    enemyPos = enemyPos,
                    enemyVel = enemyVel,
                    enemyYaw = enemyYaw,
                    hasEnemy = hasEnemy,
                };
            }

            /// <summary>Step-resolved referent kinematics: 0 = the caller-resolved enemy, 1–3 = extrapolated snapshots; false = absent, the slot drops to weight 0.</summary>
            private static bool ResolveReferent(int referent, in CostInput input, bool hasEnemy,
                float2 enemyPos, float2 enemyVel, float enemyYaw, float stepTime,
                out float2 pos, out float2 vel, out float yaw)
            {
                switch (referent)
                {
                    case 1: return Extrapolate(input.referent1, stepTime, out pos, out vel, out yaw);
                    case 2: return Extrapolate(input.referent2, stepTime, out pos, out vel, out yaw);
                    case 3: return Extrapolate(input.referent3, stepTime, out pos, out vel, out yaw);
                    default:
                        pos = enemyPos;
                        vel = enemyVel;
                        yaw = enemyYaw;
                        return hasEnemy;
                }
            }

            // Rounds rather than WrapRadians: a fast bearing rate over the horizon can unwind past one turn.
            private static float ReferenceHeadingAt(in AimReference reference, float stepTime)
            {
                var heading = reference.heading + reference.rate * stepTime;
                return heading - TwoPi * math.round(heading / TwoPi);
            }

            private static bool Extrapolate(in ReferentSnapshot snapshot, float stepTime,
                out float2 pos, out float2 vel, out float yaw)
            {
                pos = snapshot.pos + snapshot.vel * stepTime;
                vel = snapshot.vel;
                yaw = snapshot.yaw;
                return snapshot.valid;
            }

            /// <summary>Non-Position VEL basis: radial along the frame's forward, tangential keeping the LOS basis's handedness.</summary>
            private static float2 FrameVelocityRef(float2 refVel, float forwardYaw, float radialSpeed, float tangentialSpeed)
            {
                var forward = Direction(forwardYaw);
                var side = new float2(forward.y, -forward.x);
                return refVel + radialSpeed * forward + tangentialSpeed * side;
            }

            /// <summary>The frame's forward angle; the velocity frame falls back to world axes near rest.</summary>
            private static float FrameAngle(ReferentFrame frame, float refYaw, float2 refVel)
            {
                switch (frame)
                {
                    case ReferentFrame.Facing: return refYaw;
                    case ReferentFrame.Velocity:
                        return math.lengthsq(refVel) > 1e-4f ? math.atan2(-refVel.x, refVel.y) : 0f;
                    default: return 0f;
                }
            }

            private static float2 Direction(float yaw) => new(-math.sin(yaw), math.cos(yaw));
        }

        public static float Evaluate(State s, Control u, Control prevU,
            CostInput input, Config cfg, int step = 0, float stepTime = -1f,
            float exposureScale = 1f, float primaryStress = -1f, int primaryAmmo = -1,
            bool primaryOverheated = false, bool concealed = false, bool exemptEnemyCollision = false)
        {
            var resolvedTime = stepTime < 0f ? step * cfg.dt : stepTime;
            var ctx = EvalContext.Create(s, input, cfg, step, resolvedTime);
            var profileScale = BankProfileScale(u.strafe, cfg);

            ObstacleCosts(s, input, cfg, profileScale, ctx.fieldScale, out var collisionCost, out var obstacleCost,
                resolvedTime, exemptEnemyCollision && ctx.hasEnemy);
            var hullRadius = cfg.shipRadius * profileScale + cfg.collisionSafetyMargin;
            var wingmanCost = WingmanCost(s, input, cfg, hullRadius, resolvedTime, ctx.enemyPos, ctx.hasEnemy);
            var squadCost = Squad(s, ctx, input, cfg, step, resolvedTime, exposureScale,
                primaryStress, primaryAmmo, primaryOverheated, concealed);

            // Control effort (a function of u) and the velocity tracker (regulation, not reaching) stay outside the terminal ramp.
            var laneCost = Lane(s, ctx, cfg);
            if (ctx.laneWeightScale < 0f && exposureScale < 1f)
                laneCost *= exposureScale;
            var stateCost = Aim(s, ctx, cfg)
                + FacingPriorCost(s.yaw, s.vel, cfg)
                + StateRegularizers(s, input, cfg, obstacleCost)
                + wingmanCost
                + squadCost
                + Pos(s, ctx, cfg)
                + laneCost;

            var perStepCost = ControlCost(u, prevU, cfg)
                + VelocityTrackCost(s.vel, ctx.velocityRef, cfg.maxSpeedSq) * cfg.wVelTrack * ctx.velTrackScale;

            var total = stateCost + perStepCost;
            if (cfg.terminalMultiplier > 0f && cfg.horizon > 1)
            {
                var t = step / (float)(cfg.horizon - 1);
                total += math.pow(t, cfg.terminalCurve) * cfg.terminalMultiplier * stateCost;
            }

            return total + collisionCost;
        }

        internal static float WrapRadians(float angle)
        {
            if (angle > math.PI) return angle - TwoPi;
            if (angle < -math.PI) return angle + TwoPi;
            return angle;
        }

// Unguarded: the MPC solver rig reads step-0 breakdowns into its trace rows in player builds.
        public static CostBreakdown EvaluateBreakdown(State s, Control u, Control prevU,
            CostInput input, Config cfg, int step = 0, float stepTime = -1f)
        {
            var resolvedTime = stepTime < 0f ? step * cfg.dt : stepTime;
            var ctx = EvalContext.Create(s, input, cfg, step, resolvedTime);
            var profileScale = BankProfileScale(u.strafe, cfg);

            // Shares Evaluate's obstacle resolution so the two can't drift.
            ObstacleCosts(s, input, cfg, profileScale, ctx.fieldScale, out var collision, out var obstacle, resolvedTime);
            var hullRadius = cfg.shipRadius * profileScale + cfg.collisionSafetyMargin;
            var wingman = WingmanCost(s, input, cfg, hullRadius, resolvedTime, ctx.enemyPos, ctx.hasEnemy);
            var squad = Squad(s, ctx, input, cfg, step);

            var breakdown = new CostBreakdown
            {
                velocityTrack = VelocityTrackCost(s.vel, ctx.velocityRef, cfg.maxSpeedSq) * cfg.wVelTrack * ctx.velTrackScale,
                facing = Aim(s, ctx, cfg),
                facingPrior = FacingPriorCost(s.yaw, s.vel, cfg),
                pos = Pos(s, ctx, cfg),
                lane = Lane(s, ctx, cfg),
                yawRate = YawRateCost(s.yawRate, cfg.maxYawRateSq) * cfg.wYawRate,
                obstacle = obstacle,
                wingman = wingman,
                squad = squad,
                collision = collision,
                momentum = cfg.wMomentum > 0f
                    ? MomentumCost(s.vel, input.initialVel) * cfg.wMomentum
                    : 0f,
                effort = EffortCost(u) * cfg.wEffort,
                smoothness = SmoothnessCost(u, prevU, cfg)
            };

            // Mirrors Cost.Evaluate: the ramp applies to state cost (facing + prior + pos + regularizers + wingman + squad); the tracker and control terms stay per-step.
            var stateCost = breakdown.facing + breakdown.facingPrior + breakdown.yawRate + breakdown.obstacle + breakdown.wingman + breakdown.squad + breakdown.momentum + breakdown.pos + breakdown.lane;
            var total = stateCost + breakdown.effort + breakdown.smoothness + breakdown.velocityTrack;

            if (cfg.terminalMultiplier > 0f && cfg.horizon > 1)
            {
                var t = step / (float)(cfg.horizon - 1);
                total += math.pow(t, cfg.terminalCurve) * cfg.terminalMultiplier * stateCost;
            }

            // Collision is a fixed penalty outside the terminal ramp.
            breakdown.total = total + breakdown.collision;
            return breakdown;
        }

#if UNITY_EDITOR
        public static CostBreakdown EvaluateTrajectoryBreakdown(State state, Control[] sequence,
            CostInput input, Config cfg, Dynamics shp, Control lastControl)
        {
            var totalBreakdown = new CostBreakdown();
            var current = state;
            var prevU = lastControl;

            var stepTime = 0f;
            for (var i = 0; i < cfg.horizon; i++)
            {
                var u = sequence[i];
                var stepDt = cfg.StepDt(i);
                totalBreakdown.Add(EvaluateBreakdown(current, u, prevU, input, cfg, i, stepTime));
                current = Model.Step(current, u, cfg, shp, stepDt);
                stepTime += stepDt;
                prevU = u;
            }

            return totalBreakdown;
        }
#endif
    }
}
