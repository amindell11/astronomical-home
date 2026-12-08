using System.Runtime.InteropServices;
using Combat.Tethers;
using Unity.Collections;
using Unity.Mathematics;
namespace AI.Navigation.MPC
{
    [StructLayout(LayoutKind.Sequential)]
    public struct State
    {
        public float2 pos;
        public float2 vel;
        public float yaw;     // Radians
        public float yawRate; // Radians per second
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Control
    {
        public float thrust;
        public float strafe;
        public float yawTorque;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Config
    {
        public float dt;
        public int horizon;
        public float horizonStretch;

        public float StepDt(int step)
        {
            if (horizonStretch <= 1f || horizon <= 1) return dt;
            var t = step / (float)(horizon - 1);
            return dt * math.lerp(1f, horizonStretch, t);
        }

        public float wYawRate;
        public float terminalMultiplier;
        public float terminalCurve;

        public float wEffort;
        public float wSmoothnessThrust;
        public float wSmoothnessStrafe;
        public float wSmoothnessYaw;
        public float wMomentum;

        public float wFacing;
        public float facingWidth;
        public float wFacingPrior;

        public float wPos;
        public float posWidth;

        public float wObstacle;
        public float collisionPenalty;
        public float collisionSafetyMargin;

        public float aimServoAccelFraction;
        public float aimServoTau;
        public float aimServoKp;

        public float wingmanSeparationRadius;
        public float wWingmanSeparation;
        public float wFriendlyFireLane;
        public float friendlyLaneWidth;

        public float wSquadRing;
        public float squadRingRadius;
        public float squadForwardCurl;
        public float wSquadSpread;
        public float squadSpreadWidthRad;
        public float wSquadRibbon;
        public float squadRibbonMaxSpan;
        public float wSquadHerd;
        public float squadCommitWeight;
        public float wSquadOrbit;
        public float squadOrbitSpeed;
        public float wSquadAlign;
        public float wSquadExpose;
        public float squadExposeWidthRad;
        public float wSquadCover;
        public float squadCoverRim;
        public float wSquadCoverWounded;

        public float wActuatorPayoff;
        public float actuatorShadowBase;
        public float actuatorShadowScale;

        public float maxBankAngleRad;
        public float maxSpeedSq;
        public float maxYawRateSq;
        public float shipRadius;
        public float maxLatAccel;    // Best-case lateral (strafe) acceleration (m/s²) for turn-away admissibility

        // Velocity-track weight — the tracking objective's gain.
        public float wVelTrack;
    }

    public static class ConfigExtensions
    {
        /// <summary>Copies the dynamics-derived fields the cost model needs into the config — the single source of truth for config↔dynamics coupling.</summary>
        public static void ApplyDynamics(ref this Config cfg, in Movement.Dynamics dyn)
        {
            cfg.maxBankAngleRad = dyn.maxBankAngleRad;
            cfg.maxSpeedSq = dyn.maxSpeed * dyn.maxSpeed;
            cfg.maxYawRateSq = dyn.maxYawRate * dyn.maxYawRate;
            cfg.shipRadius = dyn.shipRadius;
            // Strafe force at zero speed — optimistic on purpose so the turn-away term under- not over-triggers.
            cfg.maxLatAccel = dyn.mass > 0f ? dyn.maxStrafeAcc / dyn.mass : dyn.maxStrafeAcc;
        }
    }

    /// <summary>Raw per-mate snapshot captured by Scout: either the mate's solved MPC states or its live planar kinematics.</summary>
    public readonly struct SquadMatePlan
    {
        public readonly State[] predictedStates;
        public readonly float2 pos;
        public readonly float2 vel;

        public SquadMatePlan(State[] predictedStates, float2 pos, float2 vel)
        {
            this.predictedStates = predictedStates;
            this.pos = pos;
            this.vel = vel;
        }
    }

    /// <summary>Zero-alloc view of friendly squadmates captured by Scout; SolverBuffers materializes the solver's horizon grid.</summary>
    public readonly struct SquadPlanScan
    {
        public readonly SquadMatePlan[] mates;
        public readonly int mateCount;

        public SquadPlanScan(SquadMatePlan[] mates, int mateCount)
        {
            this.mates = mates;
            this.mateCount = mateCount;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ObstacleData
    {
        public float2 position;
        public float2 velocity;
        public float radius;
        public float weight;
        public byte isFriendly;
        public byte isAsteroid;
        public byte isEnemyAnchor;
    }

    /// <summary>Read-only world data for cost evaluation; extend it to add inputs without changing Cost.Evaluate's signature or touching the Burst job.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CostInput
    {
        /// <summary>Commanded world-plane velocity (objective ‖s.vel − velocityReference‖²); NaN.x = no world command, the tracker drops.</summary>
        public float2 velocityReference;

        public NativeArray<ObstacleData> obstacles;
        public int obstacleCount;

        public NativeArray<ObstacleData> coverAsteroids;
        public int coverAsteroidCount;

        /// <summary>Tracked enemy position/velocity (linear fallback when no rollout exists) — the anchor sentence slots bind.</summary>
        public float2 enemyPos;
        public float2 enemyVel;

        /// <summary>Enemy facing direction in radians (same convention as State.yaw). NaN if no enemy.</summary>
        public float enemyYaw;
        /// <summary>Enemy yaw rate in radians/second for projection over the horizon.</summary>
        public float enemyYawRate;
        /// <summary>Projectile speed for computing lead-target facing angle. 0 = no dynamic facing.</summary>
        public float projectileSpeed;

        /// <summary>Pre-rolled enemy trajectory over the horizon. If valid, overrides linear extrapolation.</summary>
        public NativeArray<State> enemyStates;
        public int enemyStateCount;

        /// <summary>Ship velocity at the start of the rollout, the momentum cost's reference direction.</summary>
        public float2 initialVel;

        /// <summary>The decision's intent sentence; default = nothing armed (legacy path, bit-unchanged).</summary>
        public IntentSentence sentence;

        /// <summary>Live only while the aim servo owns yaw: the armed AIM slot then faces it instead of the anchor's lead.</summary>
        public AimReference aimReference;

        /// <summary>Flattened 1-tick-lagged predicted planar trajectories of nearby friendly squadmates (mateIndex * squadPlanHorizon + step).</summary>
        public NativeArray<float2> squadPlans;
        public int squadMateCount;
        public int squadPlanHorizon;
        /// <summary>This ship's initial polar angle around enemyPos at solve start (NaN if no enemy); anchors commitment inertia.</summary>
        public float initialBearingRad;
        /// <summary>Continuous hurt fraction [0..1] driving situational cover affinity when shields or hull drop.</summary>
        public float hurtFraction;

        /// <summary>Live weapon/keystone physics and tactical hazard pack for hybrid control-tape evaluation.</summary>
        public ActuatorPack actuators;

        /// <summary>A tether this ship is an end of; inactive by default.</summary>
        public TetherPull tether;
    }

    /// <summary>A live tether's pull on this ship, read off the runtime <see cref="Tether"/>. The far end keeps its sampled velocity; the rest length reels, the line snaps and times out, and the pull follows <see cref="TetherLaw"/> as it does live, at this ship's center of mass.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TetherPull
    {
        public byte active;
        public float2 farPos;
        public float2 farVel;
        public float length;
        public float stiffness;
        public float damping;
        public float maxForce;
        public float reelRate;
        public float minLength;
        public float maxStretch;
        public float secondsLeft;

        /// <summary>Reels <paramref name="length"/> over one step from <paramref name="time"/> and returns the pull's acceleration on a hull of <paramref name="mass"/>. A NaN length is a dropped line, and a line that snaps or times out drops here.</summary>
        public float2 Accel(float2 pos, float2 vel, float time, float dt, float mass, ref float length)
        {
            if (active == 0 || math.isnan(length) || mass <= 0f) return float2.zero;
            if (time + dt >= secondsLeft)
            {
                length = float.NaN;
                return float2.zero;
            }

            length = TetherLaw.Reel(length, reelRate, minLength, dt);
            var offset = farPos + farVel * time - pos;
            var distance = math.length(offset);
            if (TetherLaw.Overloaded(distance, length, maxStretch))
            {
                length = float.NaN;
                return float2.zero;
            }
            if (distance <= 1e-4f) return float2.zero;

            var dir = offset / distance;
            var tension = TetherLaw.Tension(distance, length, math.dot(farVel - vel, dir), stiffness, damping, maxForce);
            return dir * (tension / mass);
        }
    }

    internal readonly struct EditorProfilingScope : System.IDisposable
    {
        public static EditorProfilingScope Begin(string sampleName)
        {
#if UNITY_EDITOR
            UnityEngine.Profiling.Profiler.BeginSample(sampleName);
#endif
            return new EditorProfilingScope();
        }

        public void Dispose()
        {
#if UNITY_EDITOR
            UnityEngine.Profiling.Profiler.EndSample();
#endif
        }
    }

    public enum SolveWinnerKind : byte
    {
        Incumbent = 0,
        Proposal = 1,
        Sample = 2,
        EliteMean = 3,
    }

    /// <summary>Zero-allocation per-solve diagnostic snapshot populated by <see cref="SolverBuffers"/>.</summary>
    public struct SolveTelemetry
    {
        public SolveWinnerKind winnerKind;
        public int winnerIndex;
        public int eliteCount;
        public int collidingCandidates;
        public float incumbentCost;
        public float bestCandidateCost;
        public float eliteThresholdCost;
        public float winningCost;
        public bool thrustSaturated;
        public bool strafeSaturated;
        public bool yawSaturated;
    }

    // Unguarded: it is the solver rig's trace-row payload, which compiles into the player.
    public struct CostBreakdown
    {
        public float velocityTrack;
        public float facing;
        public float facingPrior;
        public float pos;
        public float yawRate;
        public float obstacle;
        public float wingman;
        public float squad;
        public float collision;
        public float momentum;
        public float effort;
        public float smoothness;
        public float actuatorPayoff;
        public float total;

        public void Add(CostBreakdown other)
        {
            velocityTrack += other.velocityTrack;
            facing += other.facing;
            facingPrior += other.facingPrior;
            pos += other.pos;
            yawRate += other.yawRate;
            obstacle += other.obstacle;
            wingman += other.wingman;
            squad += other.squad;
            collision += other.collision;
            momentum += other.momentum;
            effort += other.effort;
            smoothness += other.smoothness;
            actuatorPayoff += other.actuatorPayoff;
            total += other.total;
        }
    }
}
