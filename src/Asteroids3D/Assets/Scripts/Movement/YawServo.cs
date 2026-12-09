using Unity.Mathematics;

namespace Movement
{
    /// <summary>All angular inputs use radians; output is normalized engine yaw torque in [-1, 1].</summary>
    public static class YawServo
    {
        private const float TwoPi = 2f * math.PI;

        public static float YawTorque(float yawRad, float yawRateRad, float targetHeadingRad, float targetRateRad,
            in Dynamics dynamics, float accelFraction, float tau, float kp)
        {
            var error = targetHeadingRad - yawRad;
            error -= TwoPi * math.round(error / TwoPi);
            var accel = dynamics.yawTorque / dynamics.yawInertia * accelFraction;
            // Reserve enough distance to brake to the target rate.
            var approach = math.min(math.sqrt(2f * accel * math.abs(error)), kp * math.abs(error));
            var targetRate = math.clamp(targetRateRad + math.sign(error) * approach,
                -dynamics.maxYawRate, dynamics.maxYawRate);
            var rateError = targetRate - yawRateRad;
            var torque = dynamics.yawInertia * (dynamics.angularDrag * targetRate + rateError / tau);
            return math.clamp(torque / dynamics.yawTorque, -1f, 1f);
        }
    }
}
