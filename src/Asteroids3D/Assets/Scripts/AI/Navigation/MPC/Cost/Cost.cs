using Movement;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>Composes the fixed cost-term menu. Two axes meet here and nowhere else: the objective terms (<c>Terms/VelocityTrack</c>, <c>Terms/Facing</c>, <c>Terms/Position</c>) are parameterized per decision by the nav objective and cross the pilot-decision seam, while the solver-owned terms (<c>Terms/Obstacles</c>, <c>Terms/Regularization</c>) are ship character read from <see cref="MpcSettings"/> and never do. Burst rules out a runtime-pluggable term list, so the menu is fixed and the sentence selects within it.</summary>
    public static partial class Cost
    {
        private const float TwoPi = 2f * math.PI;

        /// <summary>Per-step sentence resolution shared by Evaluate and EvaluateBreakdown.</summary>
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
                    // An AIM with no live anchor collapses to NaN (FacingCost 0) — the priors carry delegation.
                    facingTarget = hasEnemy
                        ? WrapRadians(AnchorYaw(s.pos, enemyPos, enemyVel, input.projectileSpeed) + sentence.aim.offsetRad)
                        : float.NaN;
                    facingWeightScale = sentence.aim.weight;
                }
                else
                {
                    facingTarget = float.NaN;
                    facingWeightScale = 1f;
                }

                float2 velocityRef;
                float velTrackScale;
                if (!math.isnan(input.velocityReference.x))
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
                if (sentence.pos.armed && hasEnemy)
                {
                    posPoint = enemyPos + sentence.pos.offsetR
                        * Direction(FrameAngle(sentence.pos.frame, enemyYaw, enemyVel) + sentence.pos.offsetThetaRad);
                    posSetpoint = sentence.pos.setpoint;
                    posWeightScale = sentence.pos.weight;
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
                    enemyPos = enemyPos,
                    enemyVel = enemyVel,
                    enemyYaw = enemyYaw,
                    hasEnemy = hasEnemy,
                };
            }

            // Rounds rather than WrapRadians: a fast bearing rate over the horizon can unwind past one turn.
            private static float ReferenceHeadingAt(in AimReference reference, float stepTime)
            {
                var heading = reference.heading + reference.rate * stepTime;
                return heading - TwoPi * math.round(heading / TwoPi);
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

        /// <summary>How one step's actuator state bends its stage cost; <see cref="None"/> on the uncoupled path.</summary>
        public struct StageEffects
        {
            public float exposureScale;
            public float primaryStress;
            public int primaryAmmo;
            public bool primaryOverheated;
            public bool concealed;
            public bool exemptEnemyCollision;

            public static StageEffects None => new() { exposureScale = 1f, primaryStress = -1f, primaryAmmo = -1 };
        }

        public static float Evaluate(State s, Control u, Control prevU,
            CostInput input, Config cfg, int step = 0, float stepTime = -1f)
            => Compose(s, u, prevU, in input, in cfg, step, stepTime, StageEffects.None, out _);

        public static float Evaluate(State s, Control u, Control prevU,
            in CostInput input, in Config cfg, int step, float stepTime, in StageEffects effects)
            => Compose(s, u, prevU, in input, in cfg, step, stepTime, in effects, out _);

        internal static float WrapRadians(float angle)
        {
            if (angle > math.PI) return angle - TwoPi;
            if (angle < -math.PI) return angle + TwoPi;
            return angle;
        }

        public static CostBreakdown EvaluateBreakdown(State s, Control u, Control prevU,
            CostInput input, Config cfg, int step = 0, float stepTime = -1f)
            => EvaluateBreakdown(s, u, prevU, in input, in cfg, step, stepTime, StageEffects.None);

        public static CostBreakdown EvaluateBreakdown(State s, Control u, Control prevU,
            in CostInput input, in Config cfg, int step, float stepTime, in StageEffects effects)
        {
            Compose(s, u, prevU, in input, in cfg, step, stepTime, in effects, out var breakdown);
            return breakdown;
        }

        // The one summation: Evaluate discards the terms, so Burst inlines this and drops their stores.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static float Compose(State s, Control u, Control prevU, in CostInput input, in Config cfg,
            int step, float stepTime, in StageEffects effects, out CostBreakdown terms)
        {
            var resolvedTime = stepTime < 0f ? step * cfg.dt : stepTime;
            var ctx = EvalContext.Create(s, input, cfg, step, resolvedTime);
            var profileScale = BankProfileScale(u.strafe, cfg);

            ObstacleCosts(s, input, cfg, profileScale, out var collision, out var obstacle,
                resolvedTime, effects.exemptEnemyCollision && ctx.hasEnemy);
            var hullRadius = cfg.shipRadius * profileScale + cfg.collisionSafetyMargin;
            terms = new CostBreakdown
            {
                velocityTrack = VelocityTrackCost(s.vel, ctx.velocityRef, cfg.maxSpeedSq) * cfg.wVelTrack * ctx.velTrackScale,
                facing = Aim(s, ctx, cfg),
                facingPrior = FacingPriorCost(s.yaw, s.vel, cfg, ctx.facingWeightScale),
                pos = Pos(s, ctx, cfg),
                yawRate = YawRateCost(s.yawRate, cfg.maxYawRateSq) * cfg.wYawRate,
                obstacle = obstacle,
                wingman = WingmanCost(s, input, cfg, hullRadius, resolvedTime, ctx.enemyPos, ctx.hasEnemy),
                squad = Squad(s, ctx, input, cfg, step, resolvedTime, effects.exposureScale,
                    effects.primaryStress, effects.primaryAmmo, effects.primaryOverheated, effects.concealed),
                collision = collision,
                momentum = cfg.wMomentum > 0f ? MomentumCost(s.vel, input.initialVel) * cfg.wMomentum : 0f,
                effort = EffortCost(u) * cfg.wEffort,
                smoothness = SmoothnessCost(u, prevU, cfg),
            };

            // State terms ride the terminal ramp; control effort and the velocity tracker (regulation, not reaching) stay per-step.
            var stateCost = terms.facing + terms.facingPrior + (terms.obstacle + terms.yawRate + terms.momentum)
                + terms.wingman + terms.squad + terms.pos;
            var total = stateCost + (terms.effort + terms.smoothness + terms.velocityTrack);
            if (cfg.terminalMultiplier > 0f && cfg.horizon > 1)
            {
                var t = step / (float)(cfg.horizon - 1);
                total += math.pow(t, cfg.terminalCurve) * cfg.terminalMultiplier * stateCost;
            }

            terms.total = total + collision;
            return terms.total;
        }
    }
}
