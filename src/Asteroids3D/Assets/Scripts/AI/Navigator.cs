using System;
using Movement;
using AI.Navigation.Aim;
using AI.Navigation.Flight;
using AI.Navigation.MPC;
using AI.Scanning;
using AI.Context;
using Ships.Command;
using Ships.Registry;
using Utils;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;
using AI.Strategy;
namespace AI
{
#if UNITY_EDITOR
    public enum CostBreakdownMode
    {
        CurrentState,
        Trajectory,
    }
#endif

    /// <summary>Turns a <see cref="NavObjective"/> into per-frame movement commands: owns the control surface (velocity reference, enemy state) and routes each tick to either the <see cref="Mpc"/> solver or <see cref="DeterministicFlightController"/> per <see cref="EffectiveControllerMode"/>, seeding warm starts across handoffs. It stays the single author of the <see cref="FlightInput"/>: while <see cref="YawHandover"/> gives the aim servo yaw, <see cref="AimServo"/> replaces only the solver's yaw torque.</summary>
    [DefaultExecutionOrder(-60)]
    public class Navigator : MonoBehaviour
    {
        private const uint MpcSamplerStream = 1;
        internal const float CollisionReplanFraction = 0.20f;

        protected internal Scout scout;
        protected bool facingOverride;
        protected float facingRadOverride;
        protected internal float2 velocityReference;
        protected bool hasVelocityReference;
        protected internal float2 enemyPos;
        protected internal float2 enemyVel;
        protected internal float enemyYaw = float.NaN;
        protected internal float enemyYawRate;
        protected internal float projectileSpeed;
        protected Dynamics enemyDynamics;
        protected internal IntentSentence sentence;
        protected internal ReferentSnapshot referent1;
        protected internal ReferentSnapshot referent2;
        protected internal ReferentSnapshot referent3;
        internal AimReference costAimReference;
        private YawHandover handover;

        protected FlightInput currentCommand;
        public FlightInput CurrentCommand => currentCommand;
        internal MpcResult LastResult { get; private set; }
        private ActuatorPack actuators;
        private ShipId enemyAnchorId;
        private Dynamics? unscaledDynamicsOverride;
        private double lastSolveFixedTime = double.NaN;

        internal void SetCoupledState(in ActuatorPack pack, ShipId anchorId, Dynamics? baseDynamics)
        {
            actuators = pack;
            enemyAnchorId = anchorId;
            unscaledDynamicsOverride = baseDynamics;
        }

        protected IShipStatus context;

        [Header("Settings")]
        [FormerlySerializedAs("settings")]
        public MpcSettings mpcSettings;

        [Header("Obstacle Avoidance")]
        public bool enableObstacleAvoidance = true;

        internal Mpc mpc;
        internal DeterministicFlightController deterministic;
        internal Dynamics dynamics;
        private SeedScope navScope;
        private FlightControllerMode objectiveController = FlightControllerMode.Mpc;
        private FlightControllerMode? lastSolvedMode;
        private bool hadShield;

        /// <summary>Per-navigator override for tests; null follows <see cref="FlightControllerPolicy"/> and the objective's controller.</summary>
        public FlightControllerMode? ControllerOverride { get; set; }

        /// <summary>Test seam: when set, this fixed-step index replaces the session clock for solve staggering.</summary>
        internal int? StaggerTickOverride { get; set; }

        public FlightControllerMode EffectiveControllerMode =>
            ControllerOverride ?? FlightControllerPolicy.Resolve(objectiveController);

        /// <summary>Ballistics never cross the decision seam: the solver leads with this muzzle speed, the aim servo with the Gunner's aim reference.</summary>
        public void Initialize(IShipStatus shipContext, Dynamics dynamics, Scout scout, SeedScope navScope,
            float primaryProjectileSpeed)
        {
            context = shipContext;
            this.scout = scout;
            this.dynamics = dynamics;
            this.navScope = navScope;
            projectileSpeed = primaryProjectileSpeed;
            if (!mpcSettings)
                mpcSettings = ScriptableObject.CreateInstance<MpcSettings>();
            mpc = new Mpc(mpcSettings, dynamics, navScope.Derive(MpcSamplerStream).ToUint());
            deterministic = new DeterministicFlightController();
            handover = new YawHandover(mpcSettings);
        }

        /// <summary>Restores the freshly-initialized navigator: clears every override and rebuilds the solver so its warm-start plan and RNG stream replay from the spawn seed.</summary>
        public void ResetState()
        {
            ResetNavigation();
            AvoidanceExempt = ShipId.Invalid;
            currentCommand = default;
            LastResult = default;
            actuators = default;
            enemyAnchorId = ShipId.Invalid;
            unscaledDynamicsOverride = null;
            lastSolveFixedTime = double.NaN;
            lastSolvedMode = null;
            hadShield = false;
            mpc?.Dispose();
            mpc = new Mpc(mpcSettings, dynamics, navScope.Derive(MpcSamplerStream).ToUint());
            deterministic?.Reset();
            handover = new YawHandover(mpcSettings);
        }

        /// <summary>The ship the solver must not steer around this tick, or invalid for none.</summary>
        public ShipId AvoidanceExempt { get; private set; }

        public void ExemptFromAvoidance(ShipId ship) => AvoidanceExempt = ship;

        /// <summary>Where the current plan ends, or null before the first plan.</summary>
        public Vector2? PlanEnd => EffectiveControllerMode == FlightControllerMode.Deterministic
            ? deterministic?.LastPlanEnd
            : mpc?.PredictedStates is { Length: > 0 } plan
                ? new Vector2(plan[^1].pos.x, plan[^1].pos.y)
                : null;

        internal static float SquadSprintAimWeight(float aimWeight, float relax, float ringRadius,
            Vector2 selfPos, Vector2 enemyPos, Vector2 selfVel, float maxSpeed)
        {
            var ringErr = Mathf.Abs(Vector2.Distance(selfPos, enemyPos) - ringRadius);
            var sprint = Mathf.Clamp01((ringErr - 6f) / 14f);
            return aimWeight * (1f - sprint * Mathf.Clamp01(relax));
        }

        public FlightInput ComputeCommand(in AimReference aim)
        {
            using var _ = EditorProfilingScope.Begin("MPC.Navigator.GenerateNavCommands");
            var kin = context.Kinematics;
            dynamics = context.Dynamics;
            var mpcDynamics = unscaledDynamicsOverride ?? dynamics;
            mpc.SetDynamics(in mpcDynamics);
            var effectiveSentence = sentence;
            if (effectiveSentence.aim.armed && mpcSettings && mpcSettings.squadSprintAimRelax > 0f && !float.IsNaN(enemyYaw))
            {
                var ringRadius = mpcSettings.wActuatorPayoff > 0f
                    ? Cost.EffectiveSquadRingRadius(mpcSettings.ToConfig(), in actuators)
                    : mpcSettings.squadRingRadius;
                effectiveSentence.aim.weight = SquadSprintAimWeight(effectiveSentence.aim.weight,
                    mpcSettings.squadSprintAimRelax, ringRadius, kin.pos,
                    new Vector2(enemyPos.x, enemyPos.y), kin.vel, dynamics.maxSpeed);
            }

            handover.UpdateAuthority(effectiveSentence.aim.armed ? effectiveSentence.aim.weight : 0f);
            if (ShouldIdle())
            {
                LastResult = default;
                return currentCommand = default;
            }

            var scan = AvoidanceExempt.IsValid ? scout.ObstacleScanWithout(AvoidanceExempt) : scout.ObstacleScan;

            // Idle gaps skip solves, so dt spans whole ticks since the last solve — tick-counted
            // from the double clock so absolute session time never perturbs the float dt — capped
            // at one horizon (beyond that the warm start is fully consumed either way).
            var now = Time.fixedTimeAsDouble;
            var tickSeconds = Time.fixedDeltaTime;
            var ticksSinceSolve = double.IsNaN(lastSolveFixedTime)
                ? 1
                : System.Math.Max(1, (int)System.Math.Round((now - lastSolveFixedTime) / tickSeconds));
            lastSolveFixedTime = now;
            var sinceLastSolve = Mathf.Min(ticksSinceSolve * tickSeconds, mpcSettings.horizonSeconds);

            var servoAim = aim.live
                ? new AimReference(Cost.WrapRadians(aim.heading + effectiveSentence.aim.offsetRad), aim.rate)
                : aim;
            costAimReference = handover.ServoOwnsYaw(in servoAim) ? servoAim : AimReference.None;

            var shieldPct = Mathf.Clamp01(context.ShieldPct);
            var healthPct = Mathf.Clamp01(context.HealthPct);
            if (shieldPct > 0.01f) hadShield = true;
            var hurtFraction = hadShield
                ? 1f - Mathf.Clamp01(0.5f * shieldPct + 0.5f * healthPct)
                : 1f - healthPct;

            var inputs = new MpcInputs
            {
                kinematics = kin,
                dt = sinceLastSolve,
                velocityReference = CostVelocityReference,
                facingRad = facingOverride ? facingRadOverride : float.NaN,
                enemyPos = enemyPos,
                enemyVel = enemyVel,
                enemyYaw = enemyYaw,
                enemyYawRate = enemyYawRate,
                projectileSpeed = projectileSpeed,
                enemyDynamics = enemyDynamics,
                sentence = effectiveSentence,
                referent1 = referent1,
                referent2 = referent2,
                referent3 = referent3,
                aimReference = costAimReference,
                obstacleScan = scan,
                squadPlans = scout ? scout.SquadPlanScan : default,
                hurtFraction = hurtFraction,
                enableObstacleAvoidance = enableObstacleAvoidance,
                actuators = actuators,
                enemyAnchorId = enemyAnchorId,
            };

            var mode = EffectiveControllerMode;
            var modeChanged = lastSolvedMode.HasValue && lastSolvedMode.Value != mode;
            if (modeChanged)
            {
                if (mode == FlightControllerMode.Mpc)
                    mpc?.SeedWarmStart(currentCommand);
                else
                    deterministic?.Reset();
            }
            lastSolvedMode = mode;

            if (mode == FlightControllerMode.Deterministic && deterministic != null)
            {
                LastResult = default;
#if UNITY_EDITOR
                var detSw = System.Diagnostics.Stopwatch.StartNew();
#endif
                using (EditorProfilingScope.Begin("Flight.Deterministic.Solve"))
                    currentCommand = deterministic.Solve(in inputs, in dynamics, mpcSettings, in servoAim);
#if UNITY_EDITOR
                detSw.Stop();
                lastSolveTimeMs = (float)detSw.Elapsed.TotalMilliseconds;
                LogSolverPerformanceIfNeeded();
#endif
                return currentCommand;
            }

            var replan = ShouldReplan(in kin, scan, modeChanged);
#if UNITY_EDITOR
            var sw = System.Diagnostics.Stopwatch.StartNew();
#endif
            MpcResult result;
            if (replan)
            {
                using (EditorProfilingScope.Begin("MPC.Navigator.Solve"))
                    result = mpc.Plan(in inputs);
            }
            else
            {
                using (EditorProfilingScope.Begin("MPC.Navigator.Playback"))
                    result = mpc.Playback(in inputs);
            }
#if UNITY_EDITOR
            sw.Stop();
            lastSolveTimeMs = (float)sw.Elapsed.TotalMilliseconds;
            if (replan)
                lastCostBreakdown = EvaluateBreakdown(mpc.LastInitialState);
            LogSolverPerformanceIfNeeded();
#endif

            LastResult = result;
            ApplyControl(in result);
            handover.ObserveThreat(ObstacleThreat(in kin, result.strafe), sinceLastSolve);
            if (handover.ServoOwnsYaw(in servoAim))
                currentCommand.yawTorque = AimServo.YawTorque(in kin, in servoAim, in dynamics, mpcSettings);
            return currentCommand;
        }

        // ShipId phase spreads one wave across ticks. Interval 1 solves every tick.
        private bool ShouldReplan(in Kinematics kin, ObstacleScan scan, bool modeChanged)
        {
            var interval = mpcSettings ? Mathf.Max(1, mpcSettings.solveIntervalTicks) : 1;
            if (interval <= 1) return true;
            if (mpc == null || !mpc.HasPredictedStates || modeChanged) return true;
            if (mpc.Solver.LastCollisionFraction > CollisionReplanFraction) return true;

            mpc.Solver.ConvertObstacles(scan, enableObstacleAvoidance, mpcSettings.multiSphereObstacles,
                new float2(kin.pos.x, kin.pos.y));
            if (ObstacleThreat(in kin, currentCommand.strafe)) return true;

            var tick = StaggerTickOverride ?? FixedStepTick();
            var phase = StaggerPhase(context.Id, interval);
            var slot = tick % interval;
            if (slot < 0) slot += interval;
            return slot == phase;
        }

        internal static int StaggerPhase(ShipId id, int interval)
        {
            if (interval <= 1) return 0;
            return (int)((uint)id.GetHashCode() % (uint)interval);
        }

        internal static int FixedStepTick()
        {
            var dt = Time.fixedDeltaTime;
            if (dt <= 1e-8f) return 0;
            return (int)Math.Round(Time.fixedTimeAsDouble / dt);
        }

        // The obstacle buffer is valid only until the next solve: classify the step just solved.
        private bool ObstacleThreat(in Kinematics kin, float strafe)
        {
            var cfg = mpc.Config;
            var hullRadius = cfg.shipRadius * Cost.BankProfileScale(strafe, cfg) + cfg.collisionSafetyMargin;
            return Cost.ObstacleThreat(new float2(kin.pos.x, kin.pos.y), new float2(kin.vel.x, kin.vel.y),
                mpc.Solver.Obstacles, mpc.Solver.ObstacleCount, hullRadius, cfg.maxLatAccel);
        }

        /// <summary>A zero reference is a valid "stop", so the arm flags — not the values — gate activity: idle iff no world reference and no armed sentence slot.</summary>
        internal bool ShouldIdle() => !hasVelocityReference && !sentence.AnyArmed;

        /// <summary>What the cost layer sees as the world velocity command: NaN when disarmed, so a sentence-only objective never reads as a commanded stop.</summary>
        internal float2 CostVelocityReference =>
            hasVelocityReference ? velocityReference : new float2(float.NaN, float.NaN);

        internal void ApplyControl(in MpcResult r)
        {
            currentCommand.thrust = r.thrust;
            currentCommand.strafe = r.strafe;
            currentCommand.yawTorque = r.yawTorque;
        }

        /// <summary>The single production entry point for driving the navigator, resetting every field each call so the result depends only on the objective, never on prior state or call order. Composes the granular Set*/Clear* seam below (which tests also drive directly). The objective names its referents by identity; <paramref name="resolvedAnchor"/> and the seat snapshots are their kinematics as the host resolved them this tick, so re-applying a held decision tracks live referents and a dead rock rides in as an invalid snapshot (its slots drop to weight 0).</summary>
        public void ApplyObjective(in NavObjective objective, in EnemyTarget resolvedAnchor,
            in ReferentSnapshot rockSeat1 = default, in ReferentSnapshot rockSeat2 = default,
            in ReferentSnapshot rockSeat3 = default)
        {
            if (objective.IsIdle)
            {
                ResetNavigation();
                return;
            }

            if (objective.hasPlanarVelocity)
                SetVelocityReference(objective.planarVelocity);
            else
            {
                hasVelocityReference = false;
                velocityReference = default;
            }
            ClearFacingOverride();
            sentence = objective.sentence;
            referent1 = rockSeat1;
            referent2 = rockSeat2;
            referent3 = rockSeat3;
            objectiveController = objective.controller;

            // The builder can only arm instance slots through an anchor, so the anchor is live whenever one is.
            if (sentence.aim.armed || sentence.pos.armed || sentence.vel.armed)
                SetEnemyState(resolvedAnchor);
            else
                ClearEnemyState();
        }

        /// <summary>Resets all navigation overrides to idle. Mirrors a fresh, unarmed navigator.</summary>
        public void ResetNavigation()
        {
            hasVelocityReference = false;
            velocityReference = default;
            sentence = default;
            referent1 = default;
            referent2 = default;
            referent3 = default;
            objectiveController = FlightControllerMode.Mpc;
            ClearFacingOverride();
            ClearEnemyState();
        }

        /// <summary>Arms the tracker with a commanded world-plane velocity — the reference IS the command, so <see cref="ShouldIdle"/> keys off the arm flag and a zero reference is a valid "stop".</summary>
        public void SetVelocityReference(Vector2 reference)
        {
            velocityReference = new float2(reference.x, reference.y);
            hasVelocityReference = true;
        }

        public void SetFacingOverride(float facingRad)
        {
            facingOverride = true;
            facingRadOverride = facingRad;
        }

        public void ClearFacingOverride()
        {
            facingOverride = false;
        }

        // Converts the enemy snapshot to MPC inputs; the MPC yaw convention (fwd = (-sin, cos)) lives here at the boundary, not in the policy layer.
        private void SetEnemyState(in EnemyTarget anchor)
        {
            var k = anchor.kinematics;
            enemyPos = new float2(k.pos.x, k.pos.y);
            enemyVel = new float2(k.vel.x, k.vel.y);
            var fwd = k.Forward;
            enemyYaw = Mathf.Atan2(-fwd.x, fwd.y);
            enemyYawRate = k.yawRate * Mathf.Deg2Rad;
            enemyDynamics = anchor.dynamics;
        }

        // Leaves projectileSpeed alone: it is our own ballistics, injected once, not part of the enemy snapshot.
        private void ClearEnemyState()
        {
            enemyPos = default;
            enemyVel = default;
            enemyYaw = float.NaN;
            enemyYawRate = 0f;
            enemyDynamics = default;
        }

        private void OnDestroy()
        {
            mpc?.Dispose();
        }

#if UNITY_EDITOR
        internal SolverBuffers solver => mpc?.Solver;
        internal Config config => mpc != null ? mpc.Config : default;
        internal Control[] bestSequence => mpc?.BestSequence;
        internal State[] predictedStates => mpc?.PredictedStates;

        internal State lastInitialState => mpc != null ? mpc.LastInitialState : default;
        internal Control lastControl => mpc != null ? mpc.LastControl : default;

        [NonSerialized] public int selectedCandidateIndex = -1;
        // Scene-view scratch shared with the candidate-selection handles; sorted by cost ascending.
        internal int[] visibleCandidateIndices;
        internal int visibleCount;

        [Header("Debug Visualization")]
        [Tooltip("Show cost breakdown in Inspector")]
        public bool showCostBreakdown = true;
        [Tooltip("Which cost to display: current ship state or full trajectory")]
        public CostBreakdownMode costBreakdownMode = CostBreakdownMode.CurrentState;
        [Tooltip("Log solver performance once per second")]
        public bool logSolverPerformance = false;

        [Min(1)]
        [Tooltip("How many of the sampled candidates to draw, best-cost first")]
        public int candidateSampleCount = 32;
        [Tooltip("How fast candidate opacity falls off with cost rank")]
        public float candidateAlphaFalloff = 2f;
        [Min(1)]
        [Tooltip("Label every Nth predicted node")]
        public int labelStep = 5;

        private float nextLogTime;
        public CostBreakdown lastCostBreakdown;
        public float lastSolveTimeMs;

        internal float lastBestCost => mpc != null ? mpc.LastBestCost : 0f;

        private CostBreakdown EvaluateBreakdown(State mpcState)
        {
            var input = solver.BuildCostInput(CostVelocityReference, enemyPos, enemyVel, enemyYaw, enemyYawRate, projectileSpeed, mpcState.vel, sentence, referent1, referent2, referent3, costAimReference);
            if (costBreakdownMode == CostBreakdownMode.CurrentState)
                return Cost.EvaluateBreakdown(mpcState, bestSequence[0], lastControl, input, config);
            return Cost.EvaluateTrajectoryBreakdown(mpcState, bestSequence, input, config, dynamics, lastControl);
        }

        private void LogSolverPerformanceIfNeeded()
        {
            if (!logSolverPerformance || !(Time.time > nextLogTime)) return;
            UnityEngine.Debug.Log($"[MPC] {gameObject.name} | Solve: {lastSolveTimeMs:F2}ms | Cost: {lastBestCost:F1}");
            nextLogTime = Time.time + 1f;
        }
#endif
    }
}
