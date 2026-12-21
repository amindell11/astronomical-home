using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Solver-owned: admissibility and collision are never brain-optional, so no objective can
    // weaken them. Character-axis strength lives in MpcSettings, not in a decision.
    public static partial class Cost
    {
        /// <summary>The hard collision penalty (fixed, un-ramped) and the gated turn-away cost (ramped) are mutually exclusive per step: an overlapping hull pays only the penalty, a clear hull only turn-away.</summary>
        internal static void ObstacleCosts(State s, in CostInput input, in Config cfg,
            float hullRadius, out float collision, out float obstacle, float stepTime, bool exemptEnemy)
        {
            collision = 0f;
            obstacle = 0f;
            if (input.obstacleCount <= 0 || (cfg.collisionPenalty <= 0f && cfg.wObstacle <= 0f)) return;

            if (Collides(s.pos, input.obstacles, input.obstacleCount, hullRadius, stepTime, exemptEnemy))
                collision = cfg.collisionPenalty;
            else if (cfg.wObstacle > 0f)
                obstacle = TurnAwayCost(s.pos, s.vel, input.obstacles, input.obstacleCount,
                    hullRadius, cfg.maxLatAccel, stepTime, exemptEnemy) * cfg.wObstacle;
        }

        /// <summary>Soft wingman personal-space separation and friendly firing-lane clearance at stepTime.</summary>
        internal static float WingmanCost(State s, in CostInput input, in Config cfg,
            float hullRadius, float stepTime, float2 enemyPos, bool hasEnemy)
        {
            if (input.obstacleCount <= 0) return 0f;
            var checkSep = cfg.wWingmanSeparation > 0f && cfg.wingmanSeparationRadius > 0f;
            var checkLane = hasEnemy && cfg.wFriendlyFireLane > 0f && cfg.friendlyLaneWidth > 0f;
            if (!checkSep && !checkLane) return 0f;

            var sepWorst = 0f;
            var laneWorst = 0f;
            var invSep = checkSep ? 1f / math.max(cfg.wingmanSeparationRadius, 1e-4f) : 0f;
            var invLane = checkLane ? 1f / math.max(cfg.friendlyLaneWidth, 1e-4f) : 0f;

            for (var i = 0; i < input.obstacleCount; i++)
            {
                var obs = input.obstacles[i];
                if (obs.isFriendly == 0) continue;

                var obsPos = obs.position + obs.velocity * stepTime;

                if (checkSep)
                {
                    var softRange = obs.radius + hullRadius + cfg.wingmanSeparationRadius;
                    var distSq = math.lengthsq(obsPos - s.pos);
                    if (distSq < softRange * softRange)
                    {
                        var pen = math.saturate((softRange - math.sqrt(distSq)) * invSep);
                        sepWorst = math.max(sepWorst, pen * pen);
                    }
                }

                if (checkLane)
                {
                    // Keep out of the wingman's line of fire, and keep the wingman out of ours.
                    laneWorst = math.max(laneWorst, LaneIntrusion(s.pos, obsPos, enemyPos, cfg.friendlyLaneWidth, invLane));
                    laneWorst = math.max(laneWorst, LaneIntrusion(obsPos, s.pos, enemyPos, cfg.friendlyLaneWidth, invLane));
                }
            }

            return sepWorst * cfg.wWingmanSeparation + laneWorst * cfg.wFriendlyFireLane;
        }

        private static float LaneIntrusion(float2 blocker, float2 shooter, float2 target, float laneWidth, float invLane)
        {
            var seg = target - shooter;
            var lenSq = math.lengthsq(seg);
            if (lenSq <= 1f) return 0f;
            var t = math.dot(blocker - shooter, seg) / lenSq;
            if (t <= 0.05f || t >= 0.95f) return 0f;
            var perpSq = math.distancesq(blocker, shooter + t * seg);
            if (perpSq >= laneWidth * laneWidth) return 0f;
            var u = 1f - math.sqrt(perpSq) * invLane;
            return u * u;
        }

        /// <summary>Obstacle threat: the MPC's obstacle handling fires this step — hull overlap or collision-course turn-away, mirroring <see cref="ObstacleCosts"/>' two mutually exclusive branches.</summary>
        internal static bool ObstacleThreat(float2 pos, float2 vel,
            Unity.Collections.NativeArray<ObstacleData> obstacles, int count, float hullRadius, float maxLatAccel)
            => count > 0 && (Collides(pos, obstacles, count, hullRadius)
                || TurnAwayCost(pos, vel, obstacles, count, hullRadius, maxLatAccel) > 0f);

        /// <summary>Bank profile: cos(strafe * maxBank) is the fraction of the ship's cross-section visible in-plane — banking rolls the collider, narrowing the hull. Drives obstacle clearance.</summary>
        internal static float BankProfileScale(float strafe, in Config cfg)
            => cfg.maxBankAngleRad > 0f ? math.cos(math.abs(strafe) * cfg.maxBankAngleRad) : 1f;

        /// <summary>Hard hull-overlap test between the (bank-narrowed, margin-inflated) ship disc and any obstacle disc extrapolated linearly to stepTime.</summary>
        internal static bool Collides(float2 pos,
            Unity.Collections.NativeArray<ObstacleData> obstacles, int count, float hullRadius, float stepTime = 0f,
            bool exemptEnemy = false)
        {
            for (var i = 0; i < count; i++)
            {
                var obs = obstacles[i];
                if (exemptEnemy && obs.isEnemyAnchor != 0) continue;
                var obsPos = obs.position + obs.velocity * stepTime;
                var range = obs.radius + hullRadius;
                if (math.lengthsq(obsPos - pos) < range * range)
                    return true;
            }
            return false;
        }

        /// <summary>Collision-course-gated turn-away cost using relative velocity against moving obstacles projected to stepTime.</summary>
        internal static float TurnAwayCost(float2 pos, float2 vel,
            Unity.Collections.NativeArray<ObstacleData> obstacles, int count,
            float hullRadius, float maxLatAccel, float stepTime = 0f,
            bool exemptEnemy = false)
        {
            var halfLatAccel = 0.5f * math.max(maxLatAccel, 1e-4f);
            var worst = 0f;

            for (var i = 0; i < count; i++)
            {
                var obs = obstacles[i];
                if (exemptEnemy && obs.isEnemyAnchor != 0) continue;
                var obsPos = obs.position + obs.velocity * stepTime;
                var relVel = vel - obs.velocity;
                var speed = math.length(relVel);
                if (speed <= 1e-3f) continue;

                var velDir = relVel / speed;
                var toObs = obsPos - pos;
                var corridor = obs.radius + hullRadius;

                var along = math.dot(toObs, velDir);
                if (along <= 0f) continue;

                var perp = math.length(toObs - along * velDir);
                if (perp >= corridor) continue;

                var lateralClearanceNeeded = corridor - perp;
                var timeToObstaclePlane = along / speed;
                var maxSidestepBeforeImpact = halfLatAccel * timeToObstaclePlane * timeToObstaclePlane;
                var deficit = math.saturate(1f - maxSidestepBeforeImpact / math.max(lateralClearanceNeeded, 1e-4f));
                worst = math.max(worst, deficit * deficit);
            }
            return worst;
        }
    }
}
