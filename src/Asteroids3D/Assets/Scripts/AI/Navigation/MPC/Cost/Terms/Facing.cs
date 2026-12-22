using Movement;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Objective term: what the nose is for. Both the commanded target and its authority come from
    // the decision's NavObjective; the prior is the weight-0 floor underneath it.
    public static partial class Cost
    {
        /// <summary>Intercept-facing geometry. Ramped; 0 when no facing target is set; scaled by the anchored authority (×1 on the legacy path).</summary>
        internal static float Aim(State s, in EvalContext ctx, in Config cfg)
            => FacingCost(s.yaw, ctx.facingTarget, cfg.facingWidth) * cfg.wFacing * ctx.facingWeightScale;

        /// <summary>Yaw to a first-order intercept point, or the pure bearing for hitscan (no projectile speed).</summary>
        internal static float AnchorYaw(float2 shipPos, float2 targetPos, float2 targetVel, float projectileSpeed)
        {
            var toTarget = targetPos - shipPos;
            if (projectileSpeed > 0f)
            {
                var dist = math.length(toTarget);
                if (dist >= 1e-4f)
                    toTarget = targetPos + targetVel * (dist / projectileSpeed) - shipPos;
            }
            return math.atan2(-toTarget.x, toTarget.y);
        }

        internal static AimReference AimReferenceAt(in State ship, in CostInput input, float stepTime,
            bool hasEnemy, float2 enemyPos, float2 enemyVel)
        {
            var reference = input.aimReference;

            if (stepTime > 0f && hasEnemy && reference.followsAnchor)
            {
                var toEnemy = enemyPos - ship.pos;
                var rangeSq = math.lengthsq(toEnemy);
                if (rangeSq > 0.01f)
                {
                    var heading = AnchorYaw(ship.pos, enemyPos, enemyVel, input.projectileSpeed);
                    var relativeVel = enemyVel - ship.vel;
                    // Bearing rate avoids differentiating projectile lead at every candidate step.
                    var rate = (toEnemy.x * relativeVel.y - toEnemy.y * relativeVel.x) / rangeSq;
                    return new AimReference(WrapRadians(heading + input.anchorAimOffset), rate);
                }
            }

            // A fast bearing rate can unwind past one turn.
            var linearHeading = reference.heading + reference.rate * stepTime;
            return new AimReference(linearHeading - TwoPi * math.round(linearHeading / TwoPi),
                reference.rate, reference.followsAnchor);
        }

        internal static float RolloutYawTorque(in State ship, in AimReference reference, in Dynamics dynamics,
            in Config cfg, float stepDt, bool hasEnemy)
        {
            // Live gains can oscillate at coarse rollout steps.
            var tau = hasEnemy ? math.max(cfg.aimServoTau, 2f * stepDt) : cfg.aimServoTau;
            var kp = hasEnemy ? math.min(cfg.aimServoKp, 0.5f / stepDt) : cfg.aimServoKp;
            return YawServo.YawTorque(ship.yaw, ship.yawRate, reference.heading, reference.rate,
                in dynamics, cfg.aimServoAccelFraction, tau, kp);
        }

        /// <summary>Velocity-aligned facing prior — the weight-0 delegation floor (nose eases toward the direction of travel instead of drifting). Speed-gated so a near-rest ship's nose is free. Ramped alongside the facing term. An aim released to zero authority hands the prior the full facing weight, so a free nose flies nose-first.</summary>
        internal static float FacingPriorCost(float yaw, float2 vel, in Config cfg, float aimAuthority = 1f)
        {
            if (cfg.wFacingPrior <= 0f || math.lengthsq(vel) < 1e-4f) return 0f;
            var weight = aimAuthority > 0f ? cfg.wFacingPrior : math.max(cfg.wFacingPrior, cfg.wFacing);
            return FacingCost(yaw, math.atan2(-vel.x, vel.y), cfg.facingWidth) * weight;
        }

        /// <summary>Normalized 0-1: 0 = on target, 1 = worst possible facing (π error).</summary>
        internal static float FacingCost(float yaw, float targetYaw, float width = 1f)
        {
            if (math.isnan(targetYaw)) return 0f;
            var err = math.abs(WrapRadians(yaw - targetYaw));
            var raw = err < width ? err * err : 2f * width * err - width * width;
            var maxRaw = 2f * width * math.PI - width * width;
            return raw / math.max(maxRaw, 1e-4f);
        }
    }
}
