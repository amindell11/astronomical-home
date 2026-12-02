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

        [ReadOnly] public CostInput costInput;
        public State initialState;
        public Config cfg;
        public Dynamics dynamics;
        public Control lastControl;

        public void Execute(int candidateIndex)
        {
            var horizon = cfg.horizon;
            var offset = candidateIndex * horizon;

            var coupled = Rollout.Coupled(in cfg, in costInput.actuators);
            var action = coupled ? candidateActions[candidateIndex] : default;
            var rollout = new Rollout(initialState, lastControl, in action, in costInput, in cfg);

            var totalCost = 0f;
            for (var i = 0; i < horizon; i++)
            {
                var u = candidates[offset + i];
                totalCost += rollout.Step(ref u, i, in costInput, in cfg, in dynamics);
                candidates[offset + i] = u;
            }

            if (coupled)
            {
                action.step0Mask = rollout.Step0Mask(in costInput.actuators);
                candidateActions[candidateIndex] = action;
            }
            costs[candidateIndex] = totalCost;
        }
    }
}
