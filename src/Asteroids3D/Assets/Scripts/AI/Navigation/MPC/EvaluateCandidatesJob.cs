using AI.Navigation.Aim;
using Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace AI.Navigation.MPC
{
    [BurstCompile(CompileSynchronously = true)]
    public struct EvaluateCandidatesJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction]
        public NativeArray<Control> candidates;
        public NativeArray<float> costs;

        [ReadOnly] public CostInput costInput;
        public State initialState;
        public Config cfg;
        public Dynamics dynamics;
        public Control lastControl;

        public void Execute(int candidateIndex)
        {
            var horizon = cfg.horizon;
            var offset = candidateIndex * horizon;

            var totalCost = 0f;
            var current = initialState;
            var prevU = lastControl;

            var stepTime = 0f;
            for (var i = 0; i < horizon; i++)
            {
                var u = candidates[offset + i];
                if (costInput.aimReference.live)
                {
                    var aimHeading = costInput.aimReference.heading + costInput.aimReference.rate * stepTime;
                    u.yawTorque = AimServo.YawTorque(current.yaw, current.yawRate,
                        aimHeading, costInput.aimReference.rate, in dynamics,
                        cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
                    candidates[offset + i] = u;
                }
                var stepDt = cfg.StepDt(i);
                totalCost += Cost.Evaluate(current, u, prevU, costInput, cfg, i, stepTime);
                current = Model.Step(current, u, cfg, dynamics, stepDt);
                stepTime += stepDt;
                prevU = u;
            }

            costs[candidateIndex] = totalCost;
        }
    }
}
