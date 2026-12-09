using AI.Navigation.MPC;
using Movement;
using UnityEngine;

namespace AI.Navigation.Aim
{
    public static class AimServo
    {
        public static float YawTorque(in Kinematics self, in AimReference reference, in Dynamics dynamics,
            MpcSettings settings)
            => YawTorque(self.yaw * Mathf.Deg2Rad, self.yawRate * Mathf.Deg2Rad, reference.heading, reference.rate,
                in dynamics, settings.aimServoAccelFraction, settings.aimServoTau, settings.aimServoKp);

        public static float YawTorque(float yawRad, float yawRateRad, float targetHeadingRad, float targetRateRad,
            in Dynamics dynamics, float accelFraction, float tau, float kp)
            => YawServo.YawTorque(yawRad, yawRateRad, targetHeadingRad, targetRateRad,
                in dynamics, accelFraction, tau, kp);
    }
}
