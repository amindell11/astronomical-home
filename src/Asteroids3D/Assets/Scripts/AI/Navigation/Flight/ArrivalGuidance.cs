using Movement;
using UnityEngine;

namespace AI.Navigation.Flight
{
    public enum FlightStage
    {
        Idle = 0,
        Velocity = 1,
        Transit = 2,
        StationKeep = 3,
        Evading = 4,
    }

    /// <summary>
    /// Time-optimal braking-curve arrival with target velocity feed-forward and Transit vs StationKeep
    /// nose hysteresis so ships flip nose-first onto main engines for distant slots and swing back onto
    /// their target to settle.
    /// </summary>
    public static class ArrivalGuidance
    {
        public const float DefaultTransitEnterDist = 10f;
        public const float DefaultTransitExitDist = 5f;
        public const float DefaultBrakeMargin = 0.75f;
        public const float DefaultSettleKp = 3.5f;

        private const float ReverseTransitHeadroom = 1.15f;
        private const float MinAccel = 0.5f;
        private const float MovingSpeedSq = 0.25f;

        public static void Compute(in Kinematics self, in Dynamics dynamics, Vector2 targetPos, Vector2 targetVel,
            bool hasAimTarget, ref bool inTransit, out Vector2 desiredVel, out bool faceVelocity,
            float transitEnterDist = DefaultTransitEnterDist, float transitExitDist = DefaultTransitExitDist,
            float brakeMargin = DefaultBrakeMargin, float settleKp = DefaultSettleKp)
        {
            var toTarget = targetPos - self.pos;
            var dist = toTarget.magnitude;
            var maxSpeed = dynamics.maxSpeed > 0f ? dynamics.maxSpeed : 20f;

            if (dist < 1e-4f)
            {
                inTransit = false;
                desiredVel = Vector2.ClampMagnitude(targetVel, maxSpeed);
                faceVelocity = !hasAimTarget && desiredVel.sqrMagnitude > MovingSpeedSq;
                return;
            }

            if (!hasAimTarget)
                inTransit = dist > transitExitDist;
            else if (!inTransit && dist > transitEnterDist)
                inTransit = true;
            else if (inTransit && dist < transitExitDist)
                inTransit = false;

            var dir = toTarget / dist;
            var brakeAccel = BrakingAcceleration(in self, in dynamics, -dir, inTransit, brakeMargin);
            var vBrake = Mathf.Sqrt(2f * brakeAccel * dist);
            var vClose = Mathf.Min(vBrake, settleKp * dist);

            var feedForward = inTransit ? Vector2.ClampMagnitude(targetVel, vClose) : targetVel;
            desiredVel = Vector2.ClampMagnitude(feedForward + dir * vClose, maxSpeed);
            faceVelocity = inTransit || (!hasAimTarget && desiredVel.sqrMagnitude > MovingSpeedSq);
        }

        private static float BrakingAcceleration(in Kinematics self, in Dynamics dynamics, Vector2 brakeDir,
            bool inTransit, float brakeMargin)
        {
            var mass = dynamics.mass > 1e-4f ? dynamics.mass : 1f;
            var fwd = self.Forward;
            var right = new Vector2(fwd.y, -fwd.x);
            var bFwd = Vector2.Dot(brakeDir, fwd);
            var bRight = Vector2.Dot(brakeDir, right);

            var aFwd = Mathf.Max((bFwd >= 0f ? dynamics.forwardAcc : dynamics.reverseAcc) / mass, 0.1f);
            var aStrafe = Mathf.Max(dynamics.minStrafeAcc / mass, 0.1f);
            var denom = Mathf.Max(Mathf.Abs(bFwd) / aFwd, Mathf.Abs(bRight) / aStrafe);
            var directional = denom > 1e-4f ? 1f / denom : aFwd;

            // While flying nose-first in transit, stopping relies on reverse thrust plus linear drag.
            if (inTransit)
            {
                var reverseCap = Mathf.Max(dynamics.reverseAcc / mass, MinAccel) * ReverseTransitHeadroom;
                directional = Mathf.Min(directional, reverseCap);
            }

            var dragAssist = 0.25f * Mathf.Max(dynamics.linearDrag, 0f) * Mathf.Max(dynamics.maxSpeed, 0f);
            return Mathf.Max(brakeMargin * (directional + dragAssist), MinAccel);
        }
    }
}
