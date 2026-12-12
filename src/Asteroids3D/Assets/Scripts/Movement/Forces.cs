using Movement;
using Ships.Command;
using Ships.Loadout;
using UnityEngine;

namespace Ships.Movement
{
    public struct Forces
    {
        private static Vector2 Thrust(Kinematics kin, float input, float forwardAccl, float revAccl)
        {
            var mag = input >= 0 ? forwardAccl : revAccl;
            var thrust = kin.Forward * (input * mag);
            return thrust;
        }

        private static float YawTorque(Kinematics kin, float input, float rotationThrust)
        {
            return input * rotationThrust;
        }
        
        private static float Bank(float input, float maxBankAngle)
        {
            return -input * maxBankAngle;
        }

        internal static float MaximumStrafeForce(FlightInput cmd, ResolvedShipStats sets) =>
            cmd.lateralThrustMultiplier > 0f ? sets.maxStrafeForce * cmd.lateralThrustMultiplier : sets.maxStrafeForce;

        /// <param name="speedScale">A keystone's live multiplier on the cap, so strafe authority falls off against the cap the solver plans with.</param>
        public static Outputs ComputeOutputs(Kinematics kin, FlightInput cmd, ResolvedShipStats sets,
            float speedScale = 1f, float strafeScale = 1f, float? mass = null)
        {
            if (sets == null)
            {
                return Outputs.Zero;
            }

            var maxStrafeForce = MaximumStrafeForce(cmd, sets);
            var strafeForce = cmd.lateralThrustMultiplier > 0f
                ? maxStrafeForce
                : Mathf.Lerp(maxStrafeForce, sets.minStrafeForce, kin.Speed / (sets.maxSpeed * speedScale));
            var availableStrafeForce = strafeForce * strafeScale;
            var strafe = cmd.strafe;
            if (cmd.strafeAssistAcceleration != 0f && availableStrafeForce > 0f)
            {
                var turnForce = cmd.strafeAssistAcceleration * (mass ?? sets.mass);
                strafe = Mathf.Clamp(strafe + turnForce / availableStrafeForce, -1f, 1f);
            }

            var forward = kin.Forward;
            var right = new Vector2(forward.y, -forward.x);
            return new Outputs(
                Thrust(kin, cmd.thrust, sets.forwardForce, sets.reverseForce),
                right * (strafe * strafeForce) * strafeScale,
                YawTorque(kin, cmd.yawTorque, sets.yawTorque),
                Bank(strafe, sets.maxBankAngle)
            );
        }

    }
}
