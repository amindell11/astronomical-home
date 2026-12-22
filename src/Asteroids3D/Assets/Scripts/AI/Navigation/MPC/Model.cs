using Unity.Mathematics;
using Movement;

namespace AI.Navigation.MPC
{
    public static class Model
    {
        public static State Step(State s, Control u, Dynamics shp, float stepDt) =>
            Step(s, u, shp, stepDt, float2.zero);

        /// <summary><paramref name="externalAccel"/> is an outside pull, such as a tether, integrated beside thrust.</summary>
        public static State Step(State s, Control u, Dynamics shp, float stepDt, float2 externalAccel)
        {
            BodyAxes(s.yaw, out var fwd, out var right);
            var acc = ComputeAcceleration(u, fwd, right, shp, s.vel) + externalAccel;
            IntegrateLinear(s.pos, s.vel, acc, stepDt, shp, out var nextPos, out var nextVel);
            IntegrateAngular(s.yaw, s.yawRate, u.yawTorque, u.strafe, stepDt, shp, out var nextYaw, out var nextYawRate);

            return new State { pos = nextPos, vel = nextVel, yaw = nextYaw, yawRate = nextYawRate };
        }

        internal static Control HoldMotion(State state, Dynamics shp, float dt) =>
            InferControl(state, state, shp, dt);

        internal static Control InferControl(State before, State after, Dynamics shp, float dt)
        {
            BodyAxes(before.yaw, out var fwd, out var right);
            var force = (after.vel - before.vel * DragFactor(shp.linearDrag, dt)) * (shp.mass / dt);
            var forwardForce = math.dot(force, fwd);
            var strafe = NormalizedInput(math.dot(force, right), StrafeForce(before.vel, shp));
            var yawTorque = (after.yawRate - before.yawRate * DragFactor(shp.angularDrag, dt))
                * (shp.yawInertia / dt) - BankYawTorque(before.yawRate, strafe, shp);
            return new Control
            {
                thrust = NormalizedInput(forwardForce, ForwardForce(forwardForce, shp)),
                strafe = strafe,
                yawTorque = NormalizedInput(yawTorque, shp.yawTorque),
            };
        }

        private static float NormalizedInput(float effort, float fullEffort) =>
            fullEffort == 0f ? 0f : math.clamp(effort / fullEffort, -1f, 1f);

        private static void BodyAxes(float yaw, out float2 fwd, out float2 right)
        {
            var sin = math.sin(yaw);
            var cos = math.cos(yaw);
            fwd = new float2(-sin, cos);
            right = new float2(cos, sin);
        }

        private static float2 ComputeAcceleration(Control u, float2 fwd, float2 right, Dynamics shp, float2 vel)
        {
            var accF = ForwardForce(u.thrust, shp) * u.thrust / shp.mass;
            var accS = StrafeForce(vel, shp) * u.strafe / shp.mass;
            return fwd * accF + right * accS;
        }

        private static float ForwardForce(float signedEffort, Dynamics shp) =>
            signedEffort >= 0f ? shp.forwardAcc : shp.reverseAcc;

        private static float StrafeForce(float2 vel, Dynamics shp)
        {
            var speedPct = math.saturate(math.length(vel) / shp.maxSpeed);
            return math.lerp(shp.maxStrafeAcc, shp.minStrafeAcc, speedPct);
        }

        // Match Unity Rigidbody drag.
        private static float DragFactor(float drag, float dt) => 1f / (1f + drag * dt);

        private static void IntegrateLinear(float2 pos, float2 vel, float2 acc, float dt, Dynamics shp,
            out float2 nextPos, out float2 nextVel)
        {
            nextVel = vel * DragFactor(shp.linearDrag, dt) + acc * dt;
            var maxSpeedSq = shp.maxSpeed * shp.maxSpeed;
            if (math.lengthsq(nextVel) > maxSpeedSq)
                nextVel = math.normalize(nextVel) * shp.maxSpeed;
            nextPos = pos + nextVel * dt;
        }

        private static void IntegrateAngular(float yaw, float yawRate, float yawInput, float strafeInput,
            float dt, Dynamics shp, out float nextYaw, out float nextYawRate)
        {
            var torqueAlpha = shp.yawTorque * yawInput / shp.yawInertia
                + BankYawTorque(yawRate, strafeInput, shp) / shp.yawInertia;
            nextYawRate = yawRate * DragFactor(shp.angularDrag, dt) + torqueAlpha * dt;
            nextYawRate = math.clamp(nextYawRate, -shp.maxYawRate, shp.maxYawRate);
            nextYaw = Cost.WrapRadians(yaw + nextYawRate * dt);
        }

        // Steady bank tilts the damping axis, projecting part of the damping torque into yaw.
        private static float BankYawTorque(float yawRate, float strafeInput, Dynamics shp) =>
            shp.maxBankAngleRad > 0f
                ? -yawRate * math.sin(-strafeInput * shp.maxBankAngleRad) * shp.bankDamping
                : 0f;
    }
}
