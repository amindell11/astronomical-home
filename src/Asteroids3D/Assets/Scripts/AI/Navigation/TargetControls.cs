using AI.Navigation.MPC;
using Movement;
using Ships.Registry;
using Unity.Mathematics;

namespace AI.Navigation
{
    internal struct TargetControls
    {
        private const float SmoothingSeconds = 0.15f;

        private ShipId previousAnchor;
        private State previousState;
        private double previousFixedTime;
        private Control? estimate;

        internal Control? Observe(ShipId anchor, State state, Dynamics dynamics, double fixedTime, float stepDt)
        {
            var elapsed = fixedTime - previousFixedTime;
            if (anchor == previousAnchor && elapsed == 0d) return estimate;

            if (anchor != previousAnchor || elapsed < 0.5 * stepDt || elapsed > 1.5 * stepDt)
            {
                estimate = null;
            }
            else
            {
                var prior = estimate ?? Model.HoldMotion(previousState, dynamics, stepDt);
                var observed = Model.InferControl(previousState, state, dynamics, stepDt);
                var blend = 1f - math.exp(-stepDt / SmoothingSeconds);
                estimate = new Control
                {
                    thrust = math.lerp(prior.thrust, observed.thrust, blend),
                    strafe = math.lerp(prior.strafe, observed.strafe, blend),
                    yawTorque = math.lerp(prior.yawTorque, observed.yawTorque, blend),
                };
            }

            previousAnchor = anchor;
            previousState = state;
            previousFixedTime = fixedTime;
            return estimate;
        }
    }
}
