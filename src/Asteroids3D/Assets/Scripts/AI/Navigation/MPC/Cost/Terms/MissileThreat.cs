using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    public static partial class Cost
    {
        /// <summary>How easy a shot this ship gives a missile carrier: full when it hangs still, falling to 0 as it crosses fast enough that a missile can't turn with it. Under a lock or a tracking missile, a rock in the way costs nothing either.</summary>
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
            // Cover pays only under a lock or a tracker; paid always, the ship parks behind a rock.
            var from = math.isnan(input.missilePos.x) ? ctx.enemyPos : input.missilePos;
            if (input.sentence.missileAlarm && !Actuators.HasClearLos(s.pos, from, in input, stepTime)) return 0f;
            return weight * ease;
        }
    }
}
