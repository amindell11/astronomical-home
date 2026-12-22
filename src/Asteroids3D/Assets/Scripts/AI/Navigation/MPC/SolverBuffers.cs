using AI.Scanning;
using Movement;
using Ships.Registry;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation.MPC
{
    /// <summary>Owns the NativeArray buffers for the Burst solver: create once, Load then Solve each solve, Dispose on teardown.</summary>
    public class SolverBuffers : System.IDisposable
    {
        private const int CoverAsteroidCapacity = 4;

        private readonly uint samplerSeed;
        private uint solveCount;

        public SolverBuffers(uint seed) => samplerSeed = seed;

        private NativeArray<Control> warmStart;
        private NativeArray<Control> candidates;
        private NativeArray<float> costs;
        private NativeArray<CandidateAction> candidateActions;
        private NativeArray<Control> result;
        private NativeArray<float> resultCost;
        private NativeArray<CandidateAction> resultAction;
        private NativeArray<ObstacleData> obstacles;
        private NativeArray<ObstacleData> coverAsteroids;
        private readonly float[] coverGaps = new float[CoverAsteroidCapacity];
        private readonly int[] coverIndices = new int[CoverAsteroidCapacity];
        private NativeArray<State> enemyStates;
        private NativeArray<float4> squadPlans;
        private bool allocated;
        private int lastSquadMateCount;
        private int lastSquadPlanHorizon;

        public NativeArray<ObstacleData> Obstacles => obstacles;
        public int ObstacleCount { get; private set; }
        public NativeArray<ObstacleData> CoverAsteroids => coverAsteroids;
        public int CoverAsteroidCount { get; private set; }
        public float LastCollisionFraction { get; private set; }
        public NativeArray<State> EnemyStates => enemyStates;
        public int LastEnemyStateCount { get; private set; }

        // Editor visualization: read-only candidate sequences and costs from the most recent Solve(), valid until the next Solve() rewrites the buffers.
        public NativeArray<Control> Candidates => candidates;
        public NativeArray<float> Costs => costs;
        public int LastSampleCount { get; private set; }
        public int LastHorizon { get; private set; }
        public CandidateAction LastWinningAction { get; private set; }
        public bool LastActuatorControlled { get; private set; }
        public NativeArray<CandidateAction> CandidateActions => candidateActions;
        public CostInput LastCostInput { get; private set; }

        private State solvedState;
        private Control solvedLastControl;
        private Config solvedConfig;
        private Dynamics solvedDynamics;

        public CostInput Load(State initialState, in MpcInputs inputs, in Config cfg, MpcSettings settings)
        {
            EnsureBuffers(cfg.horizon, settings.samples);
            ConvertObstacles(inputs.obstacleScan, inputs.enableObstacleAvoidance, settings.multiSphereObstacles,
                initialState.pos, inputs.enemyAnchorId, in inputs.squadPlans);
            CopySquadPlans(in inputs.squadPlans, in cfg);
            RollEnemyTrack(in inputs, in cfg);
            return BuildCostInput(initialState, in inputs);
        }

        public CostInput BuildCostInput(State initialState, in MpcInputs inputs) => new()
        {
            velocityReference = inputs.velocityReference,
            obstacles = obstacles,
            obstacleCount = ObstacleCount,
            enemyPos = inputs.enemyPos,
            enemyVel = inputs.enemyVel,
            enemyYaw = inputs.enemyYaw,
            enemyYawRate = inputs.enemyYawRate,
            projectileSpeed = inputs.projectileSpeed,
            enemyStates = enemyStates,
            enemyStateCount = LastEnemyStateCount,
            initialVel = initialState.vel,
            sentence = inputs.sentence,
            aimReference = inputs.aimReference,
            squadPlans = squadPlans,
            squadMateCount = lastSquadMateCount,
            squadPlanHorizon = lastSquadPlanHorizon,
            initialBearingRad = !math.isnan(inputs.enemyYaw)
                ? math.atan2(initialState.pos.y - inputs.enemyPos.y, initialState.pos.x - inputs.enemyPos.x)
                : float.NaN,
            hurtFraction = math.saturate(inputs.hurtFraction),
            coverAsteroids = coverAsteroids,
            coverAsteroidCount = CoverAsteroidCount,
            actuators = inputs.actuators,
            tether = inputs.tether,
        };

        private void RollEnemyTrack(in MpcInputs inputs, in Config cfg)
        {
            var enemyDynamics = inputs.enemyDynamics;
            var hasTrack = !math.isnan(inputs.enemyYaw) && enemyDynamics.mass > 0f;
            if (!hasTrack)
            {
                LastEnemyStateCount = 0;
                return;
            }

            var enemyState = new State
            {
                pos = inputs.enemyPos,
                vel = inputs.enemyVel,
                yaw = inputs.enemyYaw,
                yawRate = inputs.enemyYawRate,
            };
            var sin = math.sin(inputs.enemyYaw);
            var cos = math.cos(inputs.enemyYaw);
            var fwd = new float2(-sin, cos);
            var right = new float2(cos, sin);
            var estimatedThrust = math.clamp(math.dot(inputs.enemyVel, fwd) / enemyDynamics.maxSpeed, -1f, 1f);
            var estimatedStrafe = math.clamp(math.dot(inputs.enemyVel, right) / enemyDynamics.maxSpeed, -1f, 1f);
            var enemyControl = new Control { thrust = estimatedThrust, strafe = estimatedStrafe };
            for (var i = 0; i < cfg.horizon; i++)
            {
                // Store step-start pose at t_i so enemyStates[0] aligns with initialState at t = 0.
                enemyStates[i] = enemyState;
                enemyState = Model.Step(enemyState, enemyControl, enemyDynamics, cfg.StepDt(i));
            }
            LastEnemyStateCount = cfg.horizon;
        }

        public float Solve(State initialState, Control[] sequence, in Config cfg, in Dynamics dynamics,
            in CostInput costInput, int samples, MpcSettings settings, Control lastControl, CandidateAction warmStartAction)
        {
            var horizon = cfg.horizon;
            LastSampleCount = samples;
            LastHorizon = horizon;
            LastCostInput = costInput;
            solvedState = initialState;
            solvedLastControl = lastControl;
            solvedConfig = cfg;
            solvedDynamics = dynamics;

            for (var i = 0; i < horizon; i++)
                warmStart[i] = sequence[i];

            // Per-ship stream, solve counter, and quantized position hash decorrelate ships/solves/poses while keeping the noise replayable across physically-identical states (raw float bits would make one ulp of pose noise pick a different stream).
            solveCount++;
            var quantizedPos = (int2)math.round(initialState.pos * 8f);
            var rngSeed = samplerSeed + solveCount * 7919u + math.hash(quantizedPos);

            var useProposals = samples >= SolveCandidatesJob.ProposalCount + 4;
            var step0Ctx = Cost.EvalContext.Create(initialState, costInput, cfg, 0, 0f);
            var facingPinned = !math.isnan(step0Ctx.facingTarget) && step0Ctx.facingWeightScale > 0f;
            var proposalYaw = float.NaN;
            var proposalTurnOnly = false;
            if (step0Ctx.velTrackScale > 0f && math.lengthsq(step0Ctx.velocityRef) > 0.25f)
            {
                var velYaw = math.atan2(-step0Ctx.velocityRef.x, step0Ctx.velocityRef.y);
                var facingDelta = facingPinned ? math.abs(Cost.WrapRadians(velYaw - step0Ctx.facingTarget)) : 0f;
                // Propose turn-and-burn when unpinned, aligned with the pinned nose (<40 deg), or reversing (>120 deg); abstain in the lateral strafe band so we don't spin off target.
                if (!facingPinned || facingDelta < 0.7f || facingDelta > 2.1f)
                    proposalYaw = velYaw;
            }
            if (math.isnan(proposalYaw) && facingPinned)
            {
                proposalYaw = step0Ctx.facingTarget;
                proposalTurnOnly = true;
            }

            // Fused generate + rollout evaluation in one Burst dispatch (inner batch 1 measured 51% better worst-frame than 8).
            new SolveCandidatesJob
            {
                warmStart = warmStart,
                candidates = candidates,
                costs = costs,
                candidateActions = candidateActions,
                warmStartAction = warmStartAction,
                costInput = costInput,
                initialState = initialState,
                cfg = cfg,
                dynamics = dynamics,
                lastControl = lastControl,
                noiseStd = settings.noiseStd,
                noiseKnots = settings.noiseKnots,
                rngSeed = rngSeed,
                sampleCount = samples,
                useProposals = useProposals,
                threatBoost = LastCollisionFraction > 0.30f,
                proposalYaw = proposalYaw,
                proposalTurnOnly = proposalTurnOnly,
            }.Schedule(samples, 1).Complete();

            // Scores the one tape in `result` against `resultAction`.
            var evaluator = new EvaluateCandidatesJob
            {
                candidates = result,
                costs = resultCost,
                costInput = costInput,
                initialState = initialState,
                cfg = cfg,
                dynamics = dynamics,
                lastControl = lastControl,
                candidateActions = resultAction,
            };

            var useCoupled = Rollout.Coupled(in cfg, in costInput.actuators);
            var winCost = IncumbentElite(sequence, horizon, samples, settings.eliteFraction, evaluator, cfg.collisionPenalty, useCoupled);
            if (useCoupled && !math.isnan(costInput.enemyYaw))
                winCost = RefineDiscreteAction(sequence, horizon, evaluator, winCost);
            return winCost;
        }

        // Reads the last Solve's inputs, so the breakdown is what that solve scored.
        public CostBreakdown Breakdown(Control[] tape, in CandidateAction action, int steps)
        {
            var input = LastCostInput;
            var rollout = new Rollout(solvedState, solvedLastControl, in action, in input, in solvedConfig);
            var sum = new CostBreakdown();
            for (var i = 0; i < steps; i++)
            {
                var u = tape[i];
                sum.Add(rollout.StepBreakdown(ref u, i, in input, in solvedConfig, in solvedDynamics));
            }
            return sum;
        }

        // Pure head-to-head counterfactual comparison on the winning RAW flight tape: eliminates flight-noise
        // bias on discrete keystone, secondary drop, stealth-hold, and charge decisions.
        private float RefineDiscreteAction(Control[] sequence, int horizon, EvaluateCandidatesJob evaluator, float currentCost)
        {
            var pack = evaluator.costInput.actuators;
            var bestAction = LastWinningAction;
            var bestCost = currentCost;
            var primaryIsCharge = pack.primary.active != 0 && pack.primary.chargeTime > 0f;
            var stealthKit = pack.keystone.active != 0 && pack.keystone.exposureScale < 0.05f;
            var currentlyConcealed = stealthKit && pack.keystone.isActiveNow != 0;
            var forceKey = pack.keystone.active != 0 && pack.keystone.forceTrigger != 0;

            void TryAction(CandidateAction trial)
            {
                Actuators.KeepCommitments(ref trial, in pack);
                for (var j = 0; j < horizon; j++)
                    result[j] = sequence[j];
                resultAction[0] = trial;
                evaluator.Run(1);
                if (resultCost[0] < bestCost)
                {
                    bestCost = resultCost[0];
                    bestAction = resultAction[0];
                }
            }

            // 1. Clean baseline with no one-shot trigger (or forced keystone) on the winning raw flight tape.
            var baseline = new CandidateAction
            {
                primaryFire = (byte)(pack.primary.active != 0 && !primaryIsCharge && !currentlyConcealed ? 1 : 0),
            };
            TryAction(baseline);

            if (currentlyConcealed && pack.primary.active != 0 && !primaryIsCharge)
            {
                var breakCloak = baseline;
                breakCloak.primaryFire = 1;
                TryAction(breakCloak);
            }

            // 2. If a charge weapon is ready or charging, test starting/continuing vs aborting cleanly.
            if (primaryIsCharge && (pack.primary.canTriggerNow != 0 || pack.primary.isChargingNow != 0))
            {
                var chargeNow = baseline;
                chargeNow.primaryFire = 1;
                TryAction(chargeNow);
            }

            // 3. Ready keystone counterfactual: commit at step 0 vs hold on the same raw flight tape.
            if (!forceKey && pack.keystone.active != 0 && pack.keystone.canTriggerNow != 0)
            {
                var commitKey = baseline;
                commitKey.keystoneFire = 1;
                TryAction(commitKey);
                if (stealthKit && pack.primary.active != 0 && !primaryIsCharge)
                {
                    commitKey.primaryFire = 0;
                    TryAction(commitKey);
                }
            }

            // 4. Ready secondary counterfactual: trigger at step 0 vs hold on the winning action.
            if (pack.secondary.active != 0 && pack.secondary.canTriggerNow != 0)
            {
                var commitSec = bestAction;
                commitSec.secondaryFire = 1;
                commitSec.secondaryStep = 0;
                TryAction(commitSec);
            }

            LastWinningAction = bestAction;
            return bestCost;
        }

        // Every contender is scored, so the emitted winner is returned with its own cost.
        private float IncumbentElite(Control[] sequence, int horizon, int samples, float eliteFraction,
            EvaluateCandidatesJob evaluator, float collisionPenalty, bool useCoupled)
        {
            LastActuatorControlled = useCoupled;
            var incumbentCost = costs[0];
            var eliteCount = math.max(1, (int)(samples * math.clamp(eliteFraction, 0.01f, 0.5f)));
            var costThreshold = FindKthSmallest(costs, samples, eliteCount);
            var collisionThreshold = collisionPenalty > 0f ? collisionPenalty * 0.5f : float.PositiveInfinity;
            var collidingCount = incumbentCost >= collisionThreshold ? 1 : 0;

            for (var j = 0; j < horizon; j++)
                result[j] = default;

            var bestIndex = 0;
            for (var i = 1; i < samples; i++)
            {
                var cCost = costs[i];
                if (cCost >= collisionThreshold) collidingCount++;
                if (cCost < costs[bestIndex]) bestIndex = i;
            }

            LastCollisionFraction = collidingCount / (float)samples;
            if (bestIndex == 0) return TakeCandidate(0, sequence, horizon, useCoupled);

            var bestAction = useCoupled ? candidateActions[bestIndex] : default;
            var counted = 0;
            for (var i = 1; i < samples; i++)
            {
                var cCost = costs[i];
                if (counted >= eliteCount || cCost > costThreshold || cCost >= incumbentCost) continue;
                if (useCoupled && !candidateActions[i].SameDiscreteMode(in bestAction)) continue;

                var offset = i * horizon;
                for (var j = 0; j < horizon; j++)
                {
                    var c = result[j];
                    var s = candidates[offset + j];
                    result[j] = new Control
                    {
                        thrust = c.thrust + s.thrust,
                        strafe = c.strafe + s.strafe,
                        yawTorque = c.yawTorque + s.yawTorque,
                    };
                }
                counted++;
            }

            if (counted >= 2)
            {
                var invCount = 1f / counted;
                for (var j = 0; j < horizon; j++)
                {
                    var c = result[j];
                    result[j] = new Control
                    {
                        thrust = math.clamp(c.thrust * invCount, -1f, 1f),
                        strafe = math.clamp(c.strafe * invCount, -1f, 1f),
                        yawTorque = math.clamp(c.yawTorque * invCount, -1f, 1f),
                    };
                }

                if (useCoupled)
                    resultAction[0] = bestAction;
                evaluator.Run(1);
                if (resultCost[0] < costs[bestIndex])
                {
                    for (var j = 0; j < horizon; j++)
                        sequence[j] = result[j];
                    LastWinningAction = useCoupled ? resultAction[0] : default;
                    return resultCost[0];
                }
            }

            return TakeCandidate(bestIndex, sequence, horizon, useCoupled);
        }

        private float TakeCandidate(int index, Control[] sequence, int horizon, bool useCoupled)
        {
            for (var j = 0; j < horizon; j++)
                sequence[j] = candidates[index * horizon + j];
            LastWinningAction = useCoupled ? candidateActions[index] : default;
            return costs[index];
        }

        /// <summary>Single-pass K-th smallest of costs[0..count-1], returned as a threshold: at least K elements have cost &lt;= it.</summary>
        private static float FindKthSmallest(NativeArray<float> costs, int count, int k)
        {
            if (k >= count) return float.MaxValue;

            var heap = new NativeArray<float>(k, Allocator.Temp);
            for (var i = 0; i < k; i++)
                heap[i] = costs[i];

            for (var i = k / 2 - 1; i >= 0; i--)
                SiftDown(heap, i, k);

            for (var i = k; i < count; i++)
            {
                if (costs[i] < heap[0])
                {
                    heap[0] = costs[i];
                    SiftDown(heap, 0, k);
                }
            }

            var result = heap[0];
            heap.Dispose();
            return result;
        }

        private static void SiftDown(NativeArray<float> heap, int i, int n)
        {
            while (true)
            {
                var largest = i;
                var left = 2 * i + 1;
                var right = 2 * i + 2;
                if (left < n && heap[left] > heap[largest]) largest = left;
                if (right < n && heap[right] > heap[largest]) largest = right;
                if (largest == i) break;
                (heap[i], heap[largest]) = (heap[largest], heap[i]);
                i = largest;
            }
        }

        private void CopySquadPlans(in SquadPlanScan scan, in Config cfg)
        {
            var stride = math.min(cfg.horizon, Scout.MaxSquadHorizon);
            for (var m = 0; m < scan.mateCount; m++)
            {
                var mate = scan.mates[m];
                var dstRow = m * stride;
                if (mate.predictedStates is { Length: > 0 } states)
                {
                    var lastIdx = states.Length - 1;
                    for (var j = 0; j < stride; j++)
                    {
                        var state = states[math.min(j, lastIdx)];
                        squadPlans[dstRow + j] = new float4(state.pos, state.vel);
                    }
                }
                else
                {
                    var elapsed = 0f;
                    for (var j = 0; j < stride; j++)
                    {
                        elapsed += cfg.StepDt(j);
                        squadPlans[dstRow + j] = new float4(mate.pos + mate.vel * elapsed, mate.vel);
                    }
                }
            }
            lastSquadMateCount = scan.mateCount;
            lastSquadPlanHorizon = stride;
        }

        internal void ConvertObstacles(ObstacleScan scan, bool useObstacles,
            bool multiSphereObstacles, float2 shipPos, ShipId enemyAnchorId, in SquadPlanScan squad = default)
        {
            var rawCount = useObstacles ? scan.count : 0;
            var hasAnchorId = enemyAnchorId.IsValid;

            // Admit each rock atomically (all lobes or none) so the buffer never holds a partial obstacle.
            var written = 0;
            for (var i = 0; i < rawCount; i++)
            {
                var obs = scan.buffer[i];

                if (obs.UsesLobes(multiSphereObstacles))
                {
                    if (written + obs.lobeCount > obstacles.Length) break;
                    for (var k = 0; k < obs.lobeCount; k++)
                    {
                        var lobe = obs.Lobe(k);
                        obstacles[written++] = Row(lobe.center, lobe.radius, in obs);
                    }
                }
                else
                {
                    if (written + 1 > obstacles.Length) break;
                    var row = Row(obs.position, obs.radius, in obs);
                    if (!obs.isAsteroid && !obs.isFriendly && hasAnchorId && obs.shipId == enemyAnchorId) row.isEnemyAnchor = 1;
                    if (obs.isFriendly && obs.shipId.IsValid)
                        row.mateIndexPlusOne = FindMate(obs.shipId, in squad);
                    obstacles[written++] = row;
                }
            }
            ObstacleCount = written;
            SelectCoverAsteroids(scan, rawCount, shipPos);
        }

        private static byte FindMate(ShipId id, in SquadPlanScan squad)
        {
            for (var m = 0; m < squad.mateCount; m++)
                if (squad.mates[m].shipId == id) return (byte)(m + 1);
            return 0;
        }

        // True obstacle radius: the ship's bank-narrowed footprint lives in the cost, not the world geometry.
        private static ObstacleData Row(Vector2 center, float radius, in DetectedObstacle obs) => new()
        {
            position = center,
            radius = radius,
            velocity = obs.velocity,
            isFriendly = obs.isFriendly ? (byte)1 : (byte)0,
            isAsteroid = obs.isAsteroid ? (byte)1 : (byte)0,
        };

        // Primary circles only. Lobes, ships, and keep-outs are not cover.
        private void SelectCoverAsteroids(in ObstacleScan scan, int rawCount, float2 shipPos)
        {
            var count = 0;
            for (var i = 0; i < rawCount; i++)
            {
                var obs = scan.buffer[i];
                if (!obs.isAsteroid) continue;
                var gap = math.distance(obs.position, shipPos) - obs.radius;
                InsertNearest(gap, i, coverGaps, coverIndices, ref count);
            }

            for (var k = 0; k < count; k++)
            {
                var obs = scan.buffer[coverIndices[k]];
                coverAsteroids[k] = Row(obs.position, obs.radius, in obs);
            }
            CoverAsteroidCount = count;
        }

        private static void InsertNearest(float gap, int index, float[] gaps, int[] indices, ref int count)
        {
            var slot = count < gaps.Length ? count : gaps.Length - 1;
            if (count == gaps.Length && gap >= gaps[slot]) return;
            if (count < gaps.Length) count++;
            while (slot > 0 && gap < gaps[slot - 1])
            {
                gaps[slot] = gaps[slot - 1];
                indices[slot] = indices[slot - 1];
                slot--;
            }
            gaps[slot] = gap;
            indices[slot] = index;
        }

        private void EnsureBuffers(int horizon, int samples)
        {
            if (allocated && warmStart.Length == horizon && costs.Length == samples)
                return;
            Dispose();
            warmStart = new NativeArray<Control>(horizon, Allocator.Persistent);
            candidates = new NativeArray<Control>(samples * horizon, Allocator.Persistent);
            costs = new NativeArray<float>(samples, Allocator.Persistent);
            candidateActions = new NativeArray<CandidateAction>(samples, Allocator.Persistent);
            // 96 (not 64): multi-sphere expansion turns each elongated rock into up to 3 rows, so a full nearest-N scan needs headroom above the raw obstacle count.
            obstacles = new NativeArray<ObstacleData>(96, Allocator.Persistent);
            coverAsteroids = new NativeArray<ObstacleData>(CoverAsteroidCapacity, Allocator.Persistent);
            enemyStates = new NativeArray<State>(horizon, Allocator.Persistent);
            squadPlans = new NativeArray<float4>(Scout.MaxSquadMates * Scout.MaxSquadHorizon, Allocator.Persistent);
            result = new NativeArray<Control>(horizon, Allocator.Persistent);
            resultCost = new NativeArray<float>(1, Allocator.Persistent);
            resultAction = new NativeArray<CandidateAction>(1, Allocator.Persistent);
            allocated = true;
        }

        public void Dispose()
        {
            if (!allocated) return;
            warmStart.Dispose();
            candidates.Dispose();
            costs.Dispose();
            candidateActions.Dispose();
            obstacles.Dispose();
            coverAsteroids.Dispose();
            enemyStates.Dispose();
            squadPlans.Dispose();
            result.Dispose();
            resultCost.Dispose();
            resultAction.Dispose();
            allocated = false;
        }
    }
}
