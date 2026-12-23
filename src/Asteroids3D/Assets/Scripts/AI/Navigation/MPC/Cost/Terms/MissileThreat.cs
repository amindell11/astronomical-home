using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    public static partial class Cost
    {
        /// <summary>How easy a shot this ship gives a missile carrier: full when it sits still in clear sight, falling to 0 as it crosses fast enough that a missile can't turn with it. Behind a rock or cloaked costs nothing.</summary>
        internal static float MissileExposure(State s, in EvalContext ctx, in CostInput input, in Config cfg,
            float stepTime, bool concealed)
        {
            var weight = cfg.wMissileExposure * input.sentence.missileThreat;
            if (weight <= 0f || !ctx.hasEnemy || concealed) return 0f;

            var rel = s.pos - ctx.enemyPos;
            // The missile leaves the rail with none of its carrier's sideways speed, so only this ship's own counts.
            var crossRate = math.abs(rel.x * s.vel.y - rel.y * s.vel.x) / math.max(math.lengthsq(rel), 1f);
            var ease = 1f - crossRate / cfg.missileCrossRate;
            if (ease <= 0f) return 0f;
            if (cfg.missileCoverCounts == 1 && !Actuators.HasClearLos(s.pos, ctx.enemyPos, in input, stepTime)) return 0f;
            if (cfg.missileCoverCounts >= 2 && input.sentence.missileInbound)
            {
                var from = math.isnan(input.missilePos.x) ? ctx.enemyPos : input.missilePos;
                if (!Actuators.HasClearLos(s.pos, from, in input, stepTime)) return 0f;
                weight *= cfg.missileInboundScale;
            }
            return cfg.missileCoverCounts == 3 ? weight * ease : weight * ease * ease;
        }
    }
}
