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
        public NativeArray<CandidateAction> candidateActions;
        public bool useCoupledActuators;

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

            var coupled = useCoupledActuators && cfg.wActuatorPayoff > 0f && costInput.actuators.AnyActive;
            var hasEnemy = !Unity.Mathematics.math.isnan(costInput.enemyYaw);
            var action = coupled ? candidateActions[candidateIndex] : default;
            var actState = coupled ? Actuators.InitRollout(in costInput.actuators, costInput.enemyPos, costInput.enemyVel) : default;

            var stepTime = 0f;
            for (var i = 0; i < horizon; i++)
            {
                var u = candidates[offset + i];
                var stepDt = cfg.StepDt(i);
                if (coupled)
                {
                    totalCost += Actuators.StepTransition(ref actState, in action, in costInput.actuators,
                        in current, in u, in prevU, in dynamics, in costInput, in cfg, i, stepTime, stepDt, hasEnemy,
                        out current, out var applied);
                    candidates[offset + i] = applied;
                    prevU = applied;
                }
                else
                {
                    if (costInput.aimReference.live)
                    {
                        var aimHeading = costInput.aimReference.heading + costInput.aimReference.rate * stepTime;
                        u.yawTorque = AimServo.YawTorque(current.yaw, current.yawRate,
                            aimHeading, costInput.aimReference.rate, in dynamics,
                            cfg.aimServoAccelFraction, cfg.aimServoTau, cfg.aimServoKp);
                        candidates[offset + i] = u;
                    }
                    totalCost += Cost.Evaluate(current, u, prevU, costInput, cfg, i, stepTime);
                    current = Model.Step(current, u, cfg, dynamics, stepDt);
                    prevU = u;
                }
                stepTime += stepDt;
            }

            if (coupled)
            {
                action.step0Mask = Actuators.PackStep0Mask(in actState, in costInput.actuators);
                candidateActions[candidateIndex] = action;
            }
            costs[candidateIndex] = totalCost;
        }
    }
}
