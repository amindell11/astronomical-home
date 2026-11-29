using AI.Navigation.Aim;
using AI.Navigation.MPC;
using Movement;
using Ships.Command;
using UnityEngine;

namespace AI.Navigation.Flight
{
    /// <summary>
    /// Closed-form inverse-dynamics autopilot: converts a desired planar velocity and yaw reference into
    /// normalized <see cref="FlightInput"/> commands using the ship's real thrust, strafe, drag, and yaw
    /// dynamics.
    /// </summary>
    public static class FlightAutopilot
    {
        public const float DefaultResponseTau = 0.12f;

        public static FlightInput Compute(in Kinematics self, in Dynamics dynamics, Vector2 desiredVel,
            in AimReference yawTarget, MpcSettings settings, float responseTau = DefaultResponseTau)
        {
            var tau = Mathf.Max(responseTau, 0.02f);
            var mass = dynamics.mass > 1e-4f ? dynamics.mass : 1f;
            var accelDesired = (desiredVel - self.vel) / tau + dynamics.linearDrag * self.vel;

            var fwd = self.Forward;
            var right = new Vector2(fwd.y, -fwd.x);
            var aFwd = Vector2.Dot(accelDesired, fwd);
            var aRight = Vector2.Dot(accelDesired, right);

            var fForce = aFwd >= 0f ? dynamics.forwardAcc : dynamics.reverseAcc;
            var thrust = fForce > 1e-4f ? Mathf.Clamp(aFwd * mass / fForce, -1f, 1f) : 0f;

            var speedPct = dynamics.maxSpeed > 1e-4f ? Mathf.Clamp01(self.vel.magnitude / dynamics.maxSpeed) : 0f;
            var sForce = Mathf.Lerp(dynamics.maxStrafeAcc, dynamics.minStrafeAcc, speedPct);
            var strafe = sForce > 1e-4f ? Mathf.Clamp(aRight * mass / sForce, -1f, 1f) : 0f;

            var hold = yawTarget.live
                ? yawTarget
                : new AimReference(self.yaw * Mathf.Deg2Rad, 0f);
            var yawTorque = AimServo.YawTorque(in self, in hold, in dynamics, settings);

            return new FlightInput
            {
                thrust = thrust,
                strafe = strafe,
                yawTorque = yawTorque,
            };
        }
    }
}
