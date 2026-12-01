using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Decentralized squad coordination over shared 1-tick-lagged predicted trajectories:
    // continuous knobs cover Bastion's curling shield-crescent, Shoal's schooling vortex, and Veil's 360-degree standoff web.
    public static partial class Cost
    {
        internal static float Squad(State s, in EvalContext ctx, in CostInput input, in Config cfg, int step)
        {
            if (!ctx.hasEnemy) return 0f;
            var hasRing = cfg.wSquadRing > 0f;
            var hasSpread = cfg.wSquadSpread > 0f;
            var hasRibbon = cfg.wSquadRibbon > 0f;
            var hasHerd = cfg.wSquadHerd > 0f;
            var hasCommit = cfg.squadCommitWeight > 0f;
            var hasOrbit = cfg.wSquadOrbit > 0f && cfg.squadOrbitSpeed > 0f;
            var hasAlign = cfg.wSquadAlign > 0f;
            var hasExpose = cfg.wSquadExpose > 0f;
            var effectiveCover = cfg.wSquadCover + cfg.wSquadCoverWounded * input.hurtFraction;
            var hasCover = effectiveCover > 0f && input.coverAsteroidCount > 0 && input.coverAsteroids.IsCreated;
            if (!hasRing && !hasSpread && !hasRibbon && !hasHerd && !hasCommit && !hasOrbit && !hasAlign && !hasExpose && !hasCover)
                return 0f;

            var rel = s.pos - ctx.enemyPos;
            var distSq = math.lengthsq(rel);
            var rDist = math.sqrt(math.max(distSq, 1e-6f));
            var rHat = rel / rDist;
            var ang = math.atan2(rel.y, rel.x);

            var eVelSq = math.lengthsq(ctx.enemyVel);
            var hasVel = eVelSq > 2.25f; // > 1.5 u/s
            var escapeAng = hasVel ? math.atan2(ctx.enemyVel.y, ctx.enemyVel.x) : 0f;

            var total = 0f;

            // 1. Elastic engagement ring with signed forward curl (+ seals escape ahead; - yields when rushed and tightens behind).
            if (hasRing)
            {
                var targetR = cfg.squadRingRadius;
                if (hasVel && cfg.squadForwardCurl != 0f)
                    targetR = math.max(8f, targetR - cfg.squadForwardCurl * math.cos(ang - escapeAng));
                var ringErr = (rDist - targetR) / 9f;
                total += cfg.wSquadRing * ringErr * ringErr;
            }

            // 2. Pairwise angular spread, topological k=2 elastic ribbon, and neighbor velocity alignment over shared mate plans.
            var mateCount = input.squadMateCount;
            var stride = input.squadPlanHorizon;
            if (mateCount > 0 && stride > 0 && input.squadPlans.IsCreated && (hasSpread || hasRibbon || hasAlign))
            {
                var clampedStep = math.min(step, stride - 1);
                var prevStep = math.max(clampedStep - 1, 0);
                var nextStep = math.min(clampedStep + 1, stride - 1);
                var canAlign = hasAlign && nextStep > prevStep && math.lengthsq(s.vel) > 1f;
                var selfDir = canAlign ? math.normalize(s.vel) : float2.zero;

                var invSigma = hasSpread ? 1f / math.max(cfg.squadSpreadWidthRad, 0.1f) : 0f;
                var spreadSum = 0f;
                var near1Sq = float.MaxValue;
                var near2Sq = float.MaxValue;
                var alignNum = 0f;
                var alignDen = 0f;

                for (var m = 0; m < mateCount; m++)
                {
                    var row = m * stride;
                    var matePos = input.squadPlans[row + clampedStep];
                    var dSq = math.distancesq(s.pos, matePos);

                    if (hasSpread)
                    {
                        var mRel = matePos - ctx.enemyPos;
                        var mAng = math.atan2(mRel.y, mRel.x);
                        var dAng = WrapRadians(ang - mAng);
                        var z = dAng * invSigma;
                        spreadSum += math.exp(-0.5f * z * z);
                    }

                    if (hasRibbon)
                    {
                        if (dSq < near1Sq)
                        {
                            near2Sq = near1Sq;
                            near1Sq = dSq;
                        }
                        else if (dSq < near2Sq)
                        {
                            near2Sq = dSq;
                        }
                    }

                    if (canAlign)
                    {
                        var mDelta = input.squadPlans[row + nextStep] - input.squadPlans[row + prevStep];
                        var mDeltaSq = math.lengthsq(mDelta);
                        if (mDeltaSq > 1e-4f)
                        {
                            var mDir = mDelta * math.rsqrt(mDeltaSq);
                            var prox = math.exp(-dSq * (1f / (2f * 26f * 26f)));
                            alignNum += prox * 0.5f * (1f - math.dot(selfDir, mDir));
                            alignDen += prox;
                        }
                    }
                }

                if (hasSpread)
                    total += cfg.wSquadSpread * spreadSum;

                if (hasRibbon)
                {
                    var maxSpan = math.max(cfg.squadRibbonMaxSpan, 4f);
                    var ribbonSum = 0f;
                    if (near1Sq < float.MaxValue)
                    {
                        var s1 = math.max(0f, math.sqrt(near1Sq) - maxSpan) / 10f;
                        ribbonSum += s1 * s1;
                    }
                    if (near2Sq < float.MaxValue)
                    {
                        var s2 = math.max(0f, math.sqrt(near2Sq) - maxSpan) / 10f;
                        ribbonSum += s2 * s2;
                    }
                    total += cfg.wSquadRibbon * ribbonSum;
                }

                if (alignDen > 1e-4f)
                    total += cfg.wSquadAlign * (alignNum / alignDen);
            }

            // 3. Forward herding bias pulling the curling arc across the enemy's escape heading.
            if (hasHerd && hasVel)
            {
                var frontBias = 0.5f * (1f - math.cos(ang - escapeAng));
                total += cfg.wSquadHerd * frontBias;
            }

            // 4. Tangential schooling vortex speed preference (handedness emerges from wSquadAlign + initial flow).
            if (hasOrbit)
            {
                var tHat = new float2(-rHat.y, rHat.x);
                var vTan = math.dot(s.vel - ctx.enemyVel, tHat);
                var orbErr = (math.abs(vTan) - cfg.squadOrbitSpeed) / math.max(cfg.squadOrbitSpeed, 6f);
                total += cfg.wSquadOrbit * orbErr * orbErr;
            }

            // 5. Nose-cone exposure aversion (0 = fearless Bastion; >0 = Shoal parts around the nose / Veil fades out of sightlines).
            if (hasExpose)
            {
                var enemyFwd = new float2(-math.sin(ctx.enemyYaw), math.cos(ctx.enemyYaw));
                var noseAng = math.acos(math.clamp(math.dot(rHat, enemyFwd), -1f, 1f));
                var ez = noseAng / math.max(cfg.squadExposeWidthRad, 0.15f);
                total += cfg.wSquadExpose * math.exp(-0.5f * ez * ez);
            }

            // 6. Angular commitment inertia (prevents dithering; lets sharp player feints make heavy flankers overshoot).
            if (hasCommit && !math.isnan(input.initialBearingRad))
            {
                var drift = WrapRadians(ang - input.initialBearingRad);
                total += cfg.squadCommitWeight * drift * drift;
            }

            // 7. Asteroid cover affinity (baseline for Veil rock-stalkers + situational hurt boost for wounded Shoal/Veil).
            if (hasCover)
            {
                var rim = math.max(cfg.squadCoverRim, 2f);
                var bestCover = 0f;
                for (var i = 0; i < input.coverAsteroidCount; i++)
                {
                    var obs = input.coverAsteroids[i];
                    if (obs.isAsteroid == 0) continue;

                    var rockToShip = s.pos - obs.position;
                    var rockDistSq = math.lengthsq(rockToShip);
                    if (rockDistSq > 42f * 42f || rockDistSq < 1e-4f) continue;

                    var rockToEnemy = ctx.enemyPos - obs.position;
                    var enemyRockDistSq = math.lengthsq(rockToEnemy);
                    if (enemyRockDistSq < 1e-4f) continue;

                    var rockDist = math.sqrt(rockDistSq);
                    var edgeDist = rockDist - obs.radius;
                    var distErr = (edgeDist - rim) / 4.5f;
                    var distScore = math.exp(-0.5f * distErr * distErr);

                    var cosSide = math.dot(rockToShip / rockDist, rockToEnemy * math.rsqrt(enemyRockDistSq));
                    // Sheltered flank/rear rim (cosSide <= 0.3) scores high; front face exposed to enemy scores near 0.
                    var sideScore = math.saturate((0.30f - cosSide) / 0.85f);
                    var coverScore = distScore * sideScore;
                    if (coverScore > bestCover) bestCover = coverScore;
                }

                total += effectiveCover * (1f - bestCover);
            }

            return total;
        }
    }
}
