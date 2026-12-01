using AI.Navigation.MPC;
using Movement;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation.Aim
{
    /// <summary>The aim servo's law: the Navigator's yaw controller that turns the ship onto the aim reference within the engine's yaw torque.</summary>
    public static class AimServo
    {
        private const float TwoPi = 2f * math.PI;

        /// <summary>Normalized yaw torque in [-1, 1], the <see cref="Ships.Command.FlightInput.yawTorque"/> scale.</summary>
        public static float YawTorque(in Kinematics self, in AimReference reference, in Dynamics dynamics,
            MpcSettings settings)
            => YawTorque(self.yaw * Mathf.Deg2Rad, self.yawRate * Mathf.Deg2Rad, reference.heading, reference.rate,
                in dynamics, settings.aimServoAccelFraction, settings.aimServoTau, settings.aimServoKp);

        public static float YawTorque(float yawRad, float yawRateRad, float targetHeadingRad, float targetRateRad,
            in Dynamics dynamics, float accelFraction, float tau, float kp)
        {
            var error = targetHeadingRad - yawRad;
            error -= TwoPi * math.round(error / TwoPi);
            var accel = dynamics.yawTorque / dynamics.yawInertia * accelFraction;
            // Braking-limited: the fastest closing rate that can still stop on the heading.
            var approach = math.min(math.sqrt(2f * accel * math.abs(error)), kp * math.abs(error));
            var targetRate = math.clamp(targetRateRad + math.sign(error) * approach,
                -dynamics.maxYawRate, dynamics.maxYawRate);
            var rateError = targetRate - yawRateRad;
            var torque = dynamics.yawInertia * (dynamics.angularDrag * targetRate + rateError / tau);
            return math.clamp(torque / dynamics.yawTorque, -1f, 1f);
        }
    }
}
