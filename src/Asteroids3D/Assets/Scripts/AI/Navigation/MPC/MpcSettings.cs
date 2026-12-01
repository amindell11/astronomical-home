using UnityEngine;

namespace AI.Navigation.MPC
{
    [CreateAssetMenu(menuName = "AI/MPC Settings", fileName = "MpcSettings")]
    public class MpcSettings : ScriptableObject
    {
        [Header("Solver")]
        [Tooltip("Total lookahead time in seconds. Longer = smoother paths but slower to react.")]
        public float horizonSeconds = 1.5f;
        [Tooltip("Time step between rollout samples. Smaller = finer resolution but more steps per horizon.")]
        public float rolloutDt = 0.1f;
        [Tooltip("Multiplier on rolloutDt at the final horizon step (1 = uniform steps, >1 stretches late steps for longer lookahead at the same step count).")]
        [Min(1f)]
        public float horizonStretch = 1f;
        [Tooltip("Number of random control sequences evaluated each solve step.")]
        public int samples = 128;
        [Tooltip("Physics ticks between MPC solves (1 = every tick, 50 Hz at the default 0.02 s step; 2 = 25 Hz). " +
                 "A skipped tick plays the last plan's thrust and strafe, and the aim servo still runs every tick. " +
                 "Each ship takes a phase from its ShipId, so a wave splits across ticks instead of solving on the same tick. " +
                 "The first tick, a controller switch, a last solve where more than 20% of candidates collided, " +
                 "or an imminent obstacle forces a solve that tick. Raising it cuts solve cost and lets the plan run longer; 1 reacts every tick.")]
        [Min(1)]
        public int solveIntervalTicks = 1;
        [Tooltip("Candidate count used when the last solve had no collisions and every obstacle has more than 12 units of clearance " +
                 "(center distance minus both radii). 0, or any value at or above samples, always uses samples. " +
                 "A closer obstacle or any collision in the last solve restores the full sample count on the next solve. " +
                 "Lowering it cheapens open-space solves and thins the search until a rock is close.")]
        [Min(0)]
        public int openSpaceSamples = 0;
        [Tooltip("Standard deviation of Gaussian noise added to the warm-start sequence for exploration.")]
        public float noiseStd = 0.25f;
        [Tooltip("Number of noise knots spread evenly over the horizon. Gaussian noise is drawn " +
                 "at each knot and linearly interpolated between them (time-correlated exploration), " +
                 "so one draw can hold a maneuver for several steps. 2 = one linear ramp across the " +
                 "whole horizon; higher = choppier, approaching per-step i.i.d. noise.")]
        [Range(2, 16)]
        public int noiseKnots = 5;
        [Tooltip("Fraction of top candidates to average (elite averaging). Higher = more stable but less reactive.")]
        [Range(0.01f, 0.5f)]
        public float eliteFraction = 0.1f;

        [Header("Tracking")]
        [Tooltip("Weight on the velocity-tracking objective: cost = wVelTrack * ‖vel - velocityReference‖² / maxSpeed². " +
                 "Per-step (un-ramped) so tracking is uniform across the horizon rather than terminal-weighted.")]
        public float wVelTrack = 5f;
        [Tooltip("Reference speed in m/s for VEL decode scaling — the speed a full-authority direction head " +
                 "commands. Near cruise speed; rig-tuned (the bingo card's authored speeds top out ~12). " +
                 "No consumer until the Stage C3 decode lands.")]
        public float speedRef = 12f;
        [Tooltip("Yaw rate cost weight. Penalizes spinning; keeps rotations smooth.")]
        public float wYawRate = 0.1f;
        [Tooltip("Peak multiplier for state costs at the end of the horizon. " +
                 "Ramps up from 0 at step 0 to this value at the final step, shaped by terminalCurve.")]
        public float terminalMultiplier = 10f;
        [Tooltip("Exponent shaping the terminal ramp. 1 = linear, >1 = late ramp (convex), <1 = early ramp (concave).")]
        public float terminalCurve = 1f;

        [Header("Control")]
        [Tooltip("Effort cost weight. Penalizes large control inputs (thrust, strafe, yaw torque).")]
        public float wEffort = 0.05f;
        [Tooltip("Smoothness weight for thrust changes between steps. Reduces forward/back jitter.")]
        public float wSmoothnessThrust = 0.005f;
        [Tooltip("Smoothness weight for strafe changes between steps. High value suppresses lateral oscillation.")]
        public float wSmoothnessStrafe = 0.05f;
        [Tooltip("Smoothness weight for yaw torque changes between steps. Reduces rotational jitter.")]
        public float wSmoothnessYaw = 0.002f;
        [Tooltip("Momentum cost weight. Penalizes velocity direction changes, rewarding smooth trajectories that maintain course.")]
        public float wMomentum = 0f;

        [Header("Aim")]
        [Tooltip("Facing weight. Steers the nose toward the intercept-lead angle (or an explicit facing override).")]
        public float wFacing = 1.0f;
        [Tooltip("Facing Huber dead-zone width in radians. Errors within this range get a gentle quadratic penalty; beyond it cost grows linearly.")]
        public float facingWidth = 0.5f;
        [Tooltip("Velocity-aligned facing prior weight — the weight-0 delegation floor: with facing authority at 0 " +
                 "the nose eases toward the direction of travel instead of drifting. Keep well below wFacing so it " +
                 "only wins when the commanded facing abstains. 0 disables (production default).")]
        public float wFacingPrior = 0f;

        [Header("Aim Servo")]
        [Tooltip("Turn acceleration: the fraction of the engine's yaw acceleration the servo plans its approach with, " +
                 "so how fast it swings the nose onto the aim reference. The remainder is torque headroom for its rate loop.")]
        public float aimServoAccelFraction = 0.21f;
        [Tooltip("Seconds over which the servo closes its yaw-rate error.")]
        public float aimServoTau = 0.06f;
        [Tooltip("Proportional gain (1/s) that caps the approach rate near the aim reference, so the nose settles instead of chattering.")]
        public float aimServoKp = 8f;
        [Tooltip("AIM authority at or above which the servo takes yaw from the MPC.")]
        public float aimServoEngageWeight = 0.9f;
        [Tooltip("AIM authority below which the servo returns yaw to the MPC. The gap below the engage weight is the hysteresis.")]
        public float aimServoReleaseWeight = 0.8f;
        [Tooltip("Seconds the MPC keeps yaw after an obstacle threat clears.")]
        public float aimServoVetoHold = 0.2f;

        [Header("Position")]
        [Tooltip("POS ceiling: the sentence slot's signed authority multiplies this weight. The term is " +
                 "normalized 0-1 (saturating), so the ceiling is what trades it off against wFacing/wVelTrack. " +
                 "Inert until a decision arms a POS slot.")]
        public float wPos = 1f;
        [Tooltip("POS saturation half-width in meters: a position error of this size costs 0.5; the cost " +
                 "saturates toward 1 beyond it (err² / (err² + posWidth²)), keeping far-away errors bounded.")]
        public float posWidth = 10f;
        [Tooltip("Error-relative POS width slope: each solve widens the saturation to " +
                 "max(posWidthSlope × initial ring error, posWidth), so a distant point keeps a usable " +
                 "gradient while posWidth stays the near-field settle floor. 0 disables (fixed width). " +
                 "2/3 is the bingo card's minefield 90→60 ratio, verified as the transit threshold on the rig.")]
        public float posWidthSlope = 2f / 3f;

        [Header("Lane")]
        [Tooltip("LANE ceiling: the sentence slot's signed authority multiplies this weight. Positive " +
                 "authority holds the enemy's fire lane, negative dodges it. Inert until a decision arms LANE.")]
        public float wLane = 1f;
        [Tooltip("Lane segment length in meters along the enemy's facing — how far downrange the fire lane reaches.")]
        public float laneRange = 60f;
        [Tooltip("LANE saturation half-width in meters: a lateral error of this size costs 0.5; the cost " +
                 "saturates toward 1 beyond it, keeping far-off-lane errors bounded.")]
        public float laneWidth = 8f;

        [Header("Obstacle Avoidance")]
        [Tooltip("Admissibility (turn-away) weight. Penalizes rollout states whose velocity leads " +
                 "into an obstacle that the ship's lateral thrust can no longer sidestep before " +
                 "reaching it (collision-course-gated, continuous, C1 at the boundary). Obstacles " +
                 "the ship already passes clear of cost nothing — a weaving pursuer steers around " +
                 "off-course rocks for free.")]
        public float wObstacle = 5f;
        [Tooltip("Fixed cost added for every rollout step whose (bank-narrowed) hull overlaps an obstacle. " +
                 "Near-binary: must decisively dominate any per-step stage cost (>=10x) so colliding " +
                 "rollouts never win the elite set.")]
        public float collisionPenalty = 10000f;
        [Tooltip("Constant safety margin added to the hull radius in the collision test, absorbing " +
                 "model error. Deliberately NOT speed-scaled — speed safety is the admissibility term's job.")]
        public float collisionSafetyMargin = 0.3f;
        [Tooltip("Represent each asteroid by its baked lobe spheres (1–3) instead of one volume-" +
                 "derived covering circle, freeing the space beside an elongated rock that the " +
                 "single circle blocked. Kill switch: OFF reverts to single-circle-per-rock. " +
                 "Unbaked obstacles and ships are single circles either way.")]
        public bool multiSphereObstacles = true;

        [Header("Wingman")]
        [Tooltip("Extra soft personal-space buffer in units beyond hull contact between friendly ships (0 disables). Keeps squadmates spaced in combat without fighting tight 8u formation slots; raising widens spread, lowering lets wingmen fly closer.")]
        [Min(0f)]
        public float wingmanSeparationRadius = 4.5f;
        [Tooltip("Soft penalty weight inside the friendly personal-space buffer (0 disables, typical 1-4). Raising pushes wingmen apart faster during brawls; lowering allows tighter clumping.")]
        [Min(0f)]
        public float wWingmanSeparation = 2f;
        [Tooltip("Soft penalty weight for sitting inside a wingman's firing line or behind a wingman blocking your own shot (0 disables, typical 1-3). Raising makes squadmates fan out laterally into clear firing lanes sooner.")]
        [Min(0f)]
        public float wFriendlyFireLane = 1.8f;
        [Tooltip("Half-width in units of the friendly firing-lane corridor cleared between a ship and its target (typical 2-5u). Raising opens wider firing lanes between wingmen; lowering allows tighter side-by-side fire.")]
        [Min(0.5f)]
        public float friendlyLaneWidth = 3f;

        [Header("Squad Coordination (Decentralized DMPC)")]
        [Tooltip("Weight holding the decentralized engagement ring around the tracked enemy (0 disables; typical 2-4). Raising tightens the ring radius; lowering lets individual combat jobs dominate.")]
        [Min(0f)]
        public float wSquadRing = 0f;
        [Tooltip("Base standoff radius in units for the decentralized encirclement ring (typical 16-28u). Raising keeps the squad further out; lowering tightens the pocket.")]
        [Min(6f)]
        public float squadRingRadius = 20f;
        [Tooltip("Signed units the encirclement ring shifts along the enemy's velocity vector (positive = Bastion curls horns closer ahead to seal escape; negative = Veil yields ground when rushed while rear flankers tighten in).")]
        public float squadForwardCurl = 2.5f;
        [Tooltip("Muro wolf-pack angular repulsion weight separating squadmates around the enemy using their 1-tick-lagged predicted trajectories (0 disables; typical 3-5). Raising spreads ships into wider crossfire arcs automatically.")]
        [Min(0f)]
        public float wSquadSpread = 0f;
        [Tooltip("Gaussian angular width in radians for wolf-pack repulsion between squadmates (typical 0.5-0.8 rad). Raising widens angular separation around the target; lowering packs ships into a tighter crescent.")]
        [Min(0.15f)]
        public float squadSpreadWidthRad = 0.62f;
        [Tooltip("Ferrante elastic-ribbon cohesion weight keeping a ship tethered to its 2 nearest topological squadmates (0 = loose wolf-pack, typical 1-2.5 for Bastion's cohesive curling crescent). Raising keeps the wall linked while still bending around asteroids.")]
        [Min(0f)]
        public float wSquadRibbon = 0f;
        [Tooltip("Comfortable cord distance in units to a ship's 2 nearest topological squadmates before elastic ribbon tension pulls them together (typical 12-20u). Raising widens the crescent; lowering compacts it.")]
        [Min(4f)]
        public float squadRibbonMaxSpan = 16f;
        [Tooltip("Forward herding bias pulling the curling arc across the enemy's escape velocity vector (0 disables; typical 1-2.5). Raising shifts the squad like a defender blocking the player's escape cone.")]
        [Min(0f)]
        public float wSquadHerd = 0f;
        [Tooltip("Light angular commitment inertia around the enemy (0 disables; typical 0.15-0.4). Prevents flank dithering and makes heavy flankers physically overshoot sharp player feints.")]
        [Min(0f)]
        public float squadCommitWeight = 0f;
        [Tooltip("Tangential schooling/orbit speed weight around the tracked enemy (0 disables; typical 2-3 for Shoal's fast swirling flybys). Rewards high tangential speed in either swirl direction.")]
        [Min(0f)]
        public float wSquadOrbit = 0f;
        [Tooltip("Preferred tangential swirl speed in units/s when wSquadOrbit is active (typical 16-24 u/s).")]
        [Min(0f)]
        public float squadOrbitSpeed = 18f;
        [Tooltip("Velocity-alignment schooling weight matching nearby squadmates' predicted heading directions (0 disables; typical 1.5-2.5 for Shoal's synchronized waves).")]
        [Min(0f)]
        public float wSquadAlign = 0f;
        [Tooltip("Soft penalty for sitting inside the enemy's forward gun cone (0 = fearless Bastion marching into guns; 2-4 = Shoal parting around the player's nose or Veil fading out of sightlines).")]
        [Min(0f)]
        public float wSquadExpose = 0f;
        [Tooltip("Gaussian angular half-width in radians of the enemy nose-cone aversion zone when wSquadExpose is active (typical 0.5-0.75 rad).")]
        [Min(0.15f)]
        public float squadExposeWidthRad = 0.6f;
        [Tooltip("Continuous aim-authority relaxation when far off the engagement ring (0 = always turret-aim, 0.7-0.9 = distant ships closing from >6u off the ring ease nose into velocity via wFacingPrior while keeping full aim lock once inside combat range).")]
        [Range(0f, 1f)]
        public float squadSprintAimRelax = 0f;
        [Tooltip("Baseline asteroid cover-affinity weight rewarding positions hugging the sheltered flank or rear rim of nearby asteroids relative to the enemy (0 = open-space fighter, 2-3 = Veil rock-to-rock stalker).")]
        [Min(0f)]
        public float wSquadCover = 0f;
        [Tooltip("Preferred distance in units from an asteroid's surface when hugging cover (typical 4.5-7u, safely outside collision clearance).")]
        [Min(2f)]
        public float squadCoverRim = 5.5f;
        [Tooltip("Situational cover-affinity boost scaled by the ship's continuous hurt fraction (0 = Bastion never seeks cover when hurt; 2.5-3.5 = wounded Shoal or Veil ships organically peel behind the nearest rock while shields or hull are low).")]
        [Min(0f)]
        public float wSquadCoverWounded = 0f;

        [Header("Coupled Actuators (Hybrid Control-Tape MPC)")]
        [Tooltip("Weight on coupled weapon, ordnance, and keystone tactical payoff inside MPC rollouts (0 disables and keeps the legacy flight-only solver; typical 2.0-3.0). Raising makes the ship prioritize clear firing windows, cover peek-tuck timing, drift-charging, cloak ambushes, and mine luring over pure formation holding.")]
        [Min(0f)]
        public float wActuatorPayoff = 0f;
        [Tooltip("Baseline hit-probability threshold [0..1] for firing a cool, full-resource weapon (typical 0.08-0.14). Lower permits aggressive opening fire; higher waits for cleaner shots even when cool.")]
        [Min(0f)]
        public float actuatorShadowBase = 0.10f;
        [Tooltip("Convex resource-scarcity threshold ramp [0..1] scaled by resourceStress^2.5 as heat climbs or magazines empty (typical 0.55-0.75). Raising makes hot or low-ammo pilots conserve their last shots and tuck behind cover to cool instead of overheating.")]
        [Min(0f)]
        public float actuatorShadowScale = 0.68f;

        public int Horizon => Mathf.CeilToInt(horizonSeconds / rolloutDt);

        public Config ToConfig(float facingTargetRad = float.NaN)
        {
            return new Config
            {
                dt = rolloutDt,
                horizon = Horizon,
                horizonStretch = horizonStretch,
                wYawRate = wYawRate,
                terminalMultiplier = terminalMultiplier,
                terminalCurve = terminalCurve,
                wEffort = wEffort,
                wSmoothnessThrust = wSmoothnessThrust,
                wSmoothnessStrafe = wSmoothnessStrafe,
                wSmoothnessYaw = wSmoothnessYaw,
                wMomentum = wMomentum,
                wFacing = wFacing,
                facingWidth = facingWidth,
                facingTarget = facingTargetRad,
                wFacingPrior = wFacingPrior,
                wPos = wPos,
                posWidth = posWidth,
                wLane = wLane,
                laneRange = laneRange,
                laneWidth = laneWidth,
                wObstacle = wObstacle,
                collisionPenalty = collisionPenalty,
                collisionSafetyMargin = collisionSafetyMargin,
                aimServoAccelFraction = aimServoAccelFraction,
                aimServoTau = aimServoTau,
                aimServoKp = aimServoKp,
                wingmanSeparationRadius = wingmanSeparationRadius,
                wWingmanSeparation = wWingmanSeparation,
                wFriendlyFireLane = wFriendlyFireLane,
                friendlyLaneWidth = friendlyLaneWidth,
                wSquadRing = wSquadRing,
                squadRingRadius = squadRingRadius,
                squadForwardCurl = squadForwardCurl,
                wSquadSpread = wSquadSpread,
                squadSpreadWidthRad = squadSpreadWidthRad,
                wSquadRibbon = wSquadRibbon,
                squadRibbonMaxSpan = squadRibbonMaxSpan,
                wSquadHerd = wSquadHerd,
                squadCommitWeight = squadCommitWeight,
                wSquadOrbit = wSquadOrbit,
                squadOrbitSpeed = squadOrbitSpeed,
                wSquadAlign = wSquadAlign,
                wSquadExpose = wSquadExpose,
                squadExposeWidthRad = squadExposeWidthRad,
                squadSprintAimRelax = squadSprintAimRelax,
                wSquadCover = wSquadCover,
                squadCoverRim = squadCoverRim,
                wSquadCoverWounded = wSquadCoverWounded,
                wActuatorPayoff = wActuatorPayoff,
                actuatorShadowBase = actuatorShadowBase,
                actuatorShadowScale = actuatorShadowScale,
                wVelTrack = wVelTrack,
            };
        }
    }
}
