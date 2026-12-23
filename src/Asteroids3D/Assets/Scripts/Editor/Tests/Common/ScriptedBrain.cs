using AI;
using AI.Context;
using AI.Strategy;
using AI.Tactics;

namespace Tests.Common
{
    public sealed class ScriptedBrain : Brain
    {
        public BrainDecision? decision;
        public override BrainDecision? Decide(AIContext ctx) => decision;
        public void ChangeStance(TacticalStance stance) => SetStance(stance);
    }
}
