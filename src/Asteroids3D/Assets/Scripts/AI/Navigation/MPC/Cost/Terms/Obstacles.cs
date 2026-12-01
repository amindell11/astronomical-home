using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Solver-owned: admissibility and collision are never brain-optional, so no objective can
    // weaken them. Character-axis strength lives in MpcSettings, not in a decision.
    public static partial class Cost
    {
        /// <summary>The hard collision penalty (fixed, un-ramped) and the gated turn-away cost (ramped) are mutually exclusive per step: an overlapping hull pays only the penalty, a clear hull only turn-away. The FIELD slot's authority scales only the turn-away branch — the penalty is never sentence-weakened.</summary>
        internal static void ObstacleCosts(State s, in CostInput input, in Config cfg,
            float profileScale, float fieldScale, out float collision, out float obstacle, float stepTime = 0f,
            bool exemptEnemy = false)
        {
            collision = 0f;
            obstacle = 0f;
            if (input.obstacleCount <= 0 || (cfg.collisionPenalty <= 0f && cfg.wObstacle <= 0f)) return;

            var hullRadius = cfg.shipRadius * profileScale + cfg.collisionSafetyMargin;
            if (Collides(s.pos, input.obstacles, input.obstacleCount, hullRadius, stepTime, exemptEnemy))
                collision = cfg.collisionPenalty;
            else if (cfg.wObstacle > 0f)
                obstacle = TurnAwayCost(s.pos, s.vel, input.obstacles, input.obstacleCount,
                    hullRadius, cfg.maxLatAccel, stepTime, exemptEnemy) * cfg.wObstacle * fieldScale;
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
                    // Corridor A: stay out of this wingman's line of fire toward the enemy.
                    var wingSeg = enemyPos - obsPos;
                    var wingLenSq = math.lengthsq(wingSeg);
                    if (wingLenSq > 1f)
                    {
                        var t = math.dot(s.pos - obsPos, wingSeg) / wingLenSq;
                        if (t > 0.05f && t < 0.95f)
                        {
                            var perpSq = math.distancesq(s.pos, obsPos + t * wingSeg);
                            if (perpSq < cfg.friendlyLaneWidth * cfg.friendlyLaneWidth)
                            {
                                var u = 1f - math.sqrt(perpSq) * invLane;
                                laneWorst = math.max(laneWorst, u * u);
                            }
                        }
                    }

                    // Corridor B: sidestep when this wingman blocks our own line of fire toward the enemy.
                    var mySeg = enemyPos - s.pos;
                    var myLenSq = math.lengthsq(mySeg);
                    if (myLenSq > 1f)
                    {
                        var t = math.dot(obsPos - s.pos, mySeg) / myLenSq;
                        if (t > 0.05f && t < 0.95f)
                        {
                            var perpSq = math.distancesq(obsPos, s.pos + t * mySeg);
                            if (perpSq < cfg.friendlyLaneWidth * cfg.friendlyLaneWidth)
                            {
                                var u = 1f - math.sqrt(perpSq) * invLane;
                                laneWorst = math.max(laneWorst, u * u);
                            }
                        }
                    }
                }
            }

            return sepWorst * cfg.wWingmanSeparation + laneWorst * cfg.wFriendlyFireLane;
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
