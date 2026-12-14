using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Decentralized squad coordination over shared 1-tick-lagged predicted trajectories:
    // continuous knobs cover Bastion's curling shield-crescent, Shoal's schooling vortex, and Veil's 360-degree standoff web.
    public static partial class Cost
    {
        /// <summary>Single source of truth for the effective engagement ring radius across Squad cost, autopilot proposals, and sprint aim handover; the ring follows the ordnance when the weapon slot is empty.</summary>
        public static float EffectiveSquadRingRadius(in Config cfg, in ActuatorPack actuators,
            float primaryStress = -1f, int primaryAmmo = -1, bool primaryOverheated = false, bool concealed = false,
            float ringScale = 1f)
        {
            var targetR = cfg.squadRingRadius;
            var ordnanceLeads = actuators.primary.active == 0;
            var lead = ordnanceLeads ? actuators.secondary : actuators.primary;
            if (lead.active == 0 || lead.maxRange <= 0f)
                return ringScale > 0f && ringScale != 1f
                    ? math.max(RingFloor(in actuators, 6f), targetR * ringScale)
                    : targetR;
            // The caller's rollout overrides track the primary only: a rollout drop must not buy the ordnance a wider ring.
            if (ordnanceLeads)
            {
                primaryStress = -1f;
                primaryAmmo = -1;
                primaryOverheated = false;
            }
            var laysFromTail = LaysFromTail(in actuators, out var dropReach);

            var weaponR = laysFromTail ? dropReach : math.min(targetR, lead.maxRange * 0.80f);
            if (lead.spreadRad > 0.05f)
            {
                var spreadR = 2.4f * math.max(actuators.targetRadius, 1.2f) / lead.spreadRad;
                weaponR = math.min(weaponR, math.max(7f, spreadR));
            }

            float readyFactor;
            if (lead.resourceKind == ResourceKind.Magazine)
            {
                var ammo = primaryAmmo >= 0 ? primaryAmmo : lead.ammoCount;
                readyFactor = ammo > 0 ? 1f : 0f;
            }
            else if (lead.resourceKind == ResourceKind.Heat)
            {
                var locked = primaryOverheated || lead.overheated != 0 || lead.venting != 0;
                var stress = primaryStress >= 0f ? primaryStress : lead.resourceStress;
                readyFactor = locked ? 0f : 1f - math.saturate((stress - 0.65f) / 0.30f);
            }
            else
            {
                var stress = primaryStress >= 0f ? primaryStress : lead.resourceStress;
                readyFactor = 1f - math.saturate((stress - 0.65f) / 0.30f);
            }
            // A live mine already out sends the layer back out until it is spent.
            if (laysFromTail && actuators.hazardCount > 0)
                readyFactor = 0f;

            targetR = math.lerp(targetR, weaponR, readyFactor);
            if (ringScale > 0f && ringScale != 1f)
                targetR = math.max(RingFloor(in actuators, 6f), targetR * ringScale);
            if (concealed) targetR = math.max(RingFloor(in actuators, 7f), targetR * 0.72f);
            return targetR;
        }

        // A gunless layer drops its mine off its own tail, so it only pays from on top of the target.
        private static bool LaysFromTail(in ActuatorPack actuators, out float dropReach)
        {
            var lead = actuators.secondary;
            dropReach = lead.hazardTriggerRadius > 0f ? lead.hazardTriggerRadius : lead.hazardRadius;
            return actuators.primary.active == 0 && lead.active != 0 && lead.dropsHazard != 0
                && lead.projectileSpeed <= 0f && dropReach > 0f;
        }

        private static float RingFloor(in ActuatorPack actuators, float standoffFloor) =>
            LaysFromTail(in actuators, out var dropReach) ? math.min(standoffFloor, dropReach) : standoffFloor;

        // Short rings scale the curl; an in-reach weapon caps the outward kite.
        internal static float CurledSquadRingRadius(in Config cfg, in ActuatorPack actuators, float baseTargetR, float cosAhead, float ringScale = 1f)
        {
            var curlScale = math.min(1f, baseTargetR / math.max(cfg.squadRingRadius, 1f));
            var floor = RingFloor(in actuators, 8f);
            if (ringScale != 1f) floor = math.min(baseTargetR, floor);
            var curled = math.max(floor, baseTargetR - cfg.squadForwardCurl * curlScale * cosAhead);
            var lead = actuators.primary.active == 0 ? actuators.secondary : actuators.primary;
            if (lead.active != 0 && lead.maxRange > 0f && baseTargetR < lead.maxRange)
                curled = math.min(curled, math.max(baseTargetR, lead.maxRange * 0.95f));
            return curled;
        }

        internal static float Squad(State s, in EvalContext ctx, in CostInput input, in Config cfg, int step,
            float stepTime = 0f, float exposureScale = 1f, float primaryStress = -1f, int primaryAmmo = -1,
            bool primaryOverheated = false, bool concealed = false)
        {
            if (!ctx.hasEnemy) return 0f;
            var mod = input.sentence.squadMod;
            var hasMod = mod.active != 0;
            var formScale = hasMod ? math.max(0f, mod.formationScale) : 1f;
            var ringScale = mod.EffectiveRingScale;
            var modExpose = hasMod ? math.max(0f, mod.exposeScale) : 1f;
            var modCover = hasMod ? math.max(0f, mod.coverScale) : 1f;
            var coverBonus = hasMod ? math.max(0f, mod.coverBonus) : 0f;
            var hasRing = cfg.wSquadRing > 0f && formScale > 0f;
            var hasSpread = cfg.wSquadSpread > 0f && formScale > 0f;
            var hasRibbon = cfg.wSquadRibbon > 0f && formScale > 0f;
            var hasHerd = cfg.wSquadHerd > 0f && formScale > 0f;
            var hasCommit = cfg.squadCommitWeight > 0f && formScale > 0f;
            var hasOrbit = cfg.wSquadOrbit > 0f && cfg.squadOrbitSpeed > 0f && formScale > 0f;
            var hasAlign = cfg.wSquadAlign > 0f && formScale > 0f;
            var effectiveExpose = cfg.wSquadExpose * exposureScale * modExpose;
            var hasExpose = effectiveExpose > 0f;
            var effectiveCover = (cfg.wSquadCover + cfg.wSquadCoverWounded * input.hurtFraction) * modCover + coverBonus;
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

            // 1. Elastic engagement ring: breathes inside real weapon reach when ready/cool, expands back out when hot/reloading.
            if (hasRing)
            {
                var targetR = EffectiveSquadRingRadius(in cfg, in input.actuators, primaryStress, primaryAmmo,
                    primaryOverheated, concealed, ringScale);
                if (hasVel && cfg.squadForwardCurl != 0f)
                    targetR = CurledSquadRingRadius(in cfg, in input.actuators, targetR, math.cos(ang - escapeAng), ringScale);
                var ringErr = (rDist - targetR) / 9f;
                total += cfg.wSquadRing * ringErr * ringErr * formScale;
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
                    total += cfg.wSquadSpread * spreadSum * formScale;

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
                    total += cfg.wSquadRibbon * ribbonSum * formScale;
                }

                if (alignDen > 1e-4f)
                    total += cfg.wSquadAlign * (alignNum / alignDen) * formScale;
            }

            // 3. Forward herding bias pulling the curling arc across the enemy's escape heading.
            if (hasHerd && hasVel)
            {
                var frontBias = 0.5f * (1f - math.cos(ang - escapeAng));
                total += cfg.wSquadHerd * frontBias * formScale;
            }

            // 4. Tangential schooling vortex speed preference (handedness emerges from wSquadAlign + initial flow).
            if (hasOrbit)
            {
                var tHat = new float2(-rHat.y, rHat.x);
                var vTan = math.dot(s.vel - ctx.enemyVel, tHat);
                var orbErr = (math.abs(vTan) - cfg.squadOrbitSpeed) / math.max(cfg.squadOrbitSpeed, 6f);
                total += cfg.wSquadOrbit * orbErr * orbErr * formScale;
            }

            // 5. Nose-cone exposure aversion (occluded by scanned asteroids and range-attenuated past 28u).
            if (hasExpose)
            {
                var rangeFactor = math.saturate((44f - rDist) / 16f);
                if (rangeFactor > 0f && Actuators.HasClearLos(s.pos, ctx.enemyPos, in input, stepTime))
                {
                    var enemyFwd = new float2(-math.sin(ctx.enemyYaw), math.cos(ctx.enemyYaw));
                    var noseAng = math.acos(math.clamp(math.dot(rHat, enemyFwd), -1f, 1f));
                    var ez = noseAng / math.max(cfg.squadExposeWidthRad, 0.15f);
                    total += effectiveExpose * rangeFactor * math.exp(-0.5f * ez * ez);
                }
            }

            // 6. Angular commitment inertia (prevents dithering; lets sharp player feints make heavy flankers overshoot).
            if (hasCommit && !math.isnan(input.initialBearingRad))
            {
                var drift = WrapRadians(ang - input.initialBearingRad);
                total += cfg.squadCommitWeight * drift * drift * formScale;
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
