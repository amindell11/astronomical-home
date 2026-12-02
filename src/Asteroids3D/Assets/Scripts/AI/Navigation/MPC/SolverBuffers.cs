using Movement;
using Ships.Registry;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    /// <summary>Owns the NativeArray buffers for the Burst solver: create once, call Solve each frame, Dispose on teardown.</summary>
    public class SolverBuffers : System.IDisposable
    {
        /// <summary>Optional global base-seed override (benchmark reproducibility): pins every ship to one base so a chase replays identically; null uses the injected per-ship seed. Interim world-scoped seam — see CLAUDE.md dependency philosophy.</summary>
        public static uint? SamplerSeedOverride;

        private readonly uint samplerSeed;
        private uint solveCount;
        public const int CoverAsteroidCapacity = 4;

        private float lastCollisionFraction;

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
        private int coverAsteroidCount;
        private readonly float[] coverGaps = new float[CoverAsteroidCapacity];
        private readonly int[] coverIndices = new int[CoverAsteroidCapacity];
        private NativeArray<State> enemyStates;
        private NativeArray<float2> squadPlans;
        private bool allocated;
        private int lastObstacleCount;
        private int lastSquadMateCount;
        private int lastSquadPlanHorizon;

        public NativeArray<ObstacleData> Obstacles => obstacles;
        public int ObstacleCount => lastObstacleCount;
        public NativeArray<ObstacleData> CoverAsteroids => coverAsteroids;
        public int CoverAsteroidCount => coverAsteroidCount;
        public float LastCollisionFraction => lastCollisionFraction;
        public NativeArray<State> EnemyStates => enemyStates;
        public int LastEnemyStateCount { get; private set; }
        public NativeArray<float2> SquadPlans => squadPlans;

        // Editor visualization: read-only candidate sequences and costs from the most recent Solve(), valid until the next Solve() rewrites the buffers.
        public NativeArray<Control> Candidates => candidates;
        public NativeArray<float> Costs => costs;
        public int LastSampleCount { get; private set; }
        public int LastHorizon { get; private set; }
        public SolveTelemetry LastTelemetry { get; private set; }
        public CandidateAction LastWinningAction { get; private set; }
        public bool LastActuatorControlled { get; private set; }

        public float Solve(State initialState, Control[] sequence,
            Config cfg, Dynamics dynamics,
            AI.Scanning.ObstacleScan scan, bool useObstacles, bool multiSphereObstacles,
            float2 velocityReference,
            float2 enemyPos, float2 enemyVel, float enemyYaw, float enemyYawRate,
            Dynamics enemyDynamics, float projectileSpeed, in IntentSentence sentence, in AimReference aimReference,
            in ReferentSnapshot referent1, in ReferentSnapshot referent2, in ReferentSnapshot referent3,
            int samples, float noiseStd, int noiseKnots, Control lastControl,
            float eliteFraction = 0.1f, SquadPlanScan squadScan = default, float hurtFraction = 0f,
            int sampleCapacity = 0, ActuatorPack actuators = default, CandidateAction warmStartAction = default,
            ShipId enemyAnchorId = default)
        {
            var horizon = cfg.horizon;
            EnsureBuffers(horizon, math.max(samples, sampleCapacity));
            LastSampleCount = samples;
            LastHorizon = horizon;

            for (var i = 0; i < horizon; i++)
                warmStart[i] = sequence[i];

            ConvertObstacles(scan, useObstacles, multiSphereObstacles, initialState.pos, enemyAnchorId);
            CopySquadPlans(in squadScan, in cfg);

            var hasEnemyRollout = !math.isnan(enemyYaw) && enemyDynamics.mass > 0f;
            var enemyStateCount = 0;
            if (hasEnemyRollout)
            {
                var enemyState = new State
                {
                    pos = enemyPos,
                    vel = enemyVel,
                    yaw = enemyYaw,
                    yawRate = enemyYawRate,
                };
                var sin = math.sin(enemyYaw);
                var cos = math.cos(enemyYaw);
                var fwd = new float2(-sin, cos);
                var right = new float2(cos, sin);
                var estimatedThrust = math.clamp(math.dot(enemyVel, fwd) / enemyDynamics.maxSpeed, -1f, 1f);
                var estimatedStrafe = math.clamp(math.dot(enemyVel, right) / enemyDynamics.maxSpeed, -1f, 1f);
                var enemyControl = new Control { thrust = estimatedThrust, strafe = estimatedStrafe };
                for (var i = 0; i < horizon; i++)
                {
                    // Store step-start pose at t_i so enemyStates[0] aligns with initialState at t = 0.
                    enemyStates[i] = enemyState;
                    enemyState = Model.Step(enemyState, enemyControl, cfg, enemyDynamics, cfg.StepDt(i));
                }
                enemyStateCount = horizon;
            }
            LastEnemyStateCount = enemyStateCount;

            var initialBearing = !math.isnan(enemyYaw)
                ? math.atan2(initialState.pos.y - enemyPos.y, initialState.pos.x - enemyPos.x)
                : float.NaN;

            var costInput = new CostInput
            {
                velocityReference = velocityReference,
                obstacles = obstacles,
                obstacleCount = lastObstacleCount,
                enemyPos = enemyPos,
                enemyVel = enemyVel,
                enemyYaw = enemyYaw,
                enemyYawRate = enemyYawRate,
                projectileSpeed = projectileSpeed,
                enemyStates = enemyStates,
                enemyStateCount = enemyStateCount,
                initialVel = initialState.vel,
                sentence = sentence,
                referent1 = referent1,
                referent2 = referent2,
                referent3 = referent3,
                aimReference = aimReference,
                squadPlans = squadPlans,
                squadMateCount = lastSquadMateCount,
                squadPlanHorizon = lastSquadPlanHorizon,
                initialBearingRad = initialBearing,
                hurtFraction = math.saturate(hurtFraction),
                coverAsteroids = coverAsteroids,
                coverAsteroidCount = coverAsteroidCount,
                actuators = actuators,
            };

            // Per-ship stream, solve counter, and quantized position hash decorrelate ships/solves/poses while keeping the noise replayable across physically-identical states (raw float bits would make one ulp of pose noise pick a different stream).
            solveCount++;
            var baseSeed = SamplerSeedOverride ?? samplerSeed;
            var quantizedPos = (int2)math.round(initialState.pos * 8f);
            var rngSeed = baseSeed + solveCount * 7919u + math.hash(quantizedPos);

            var useProposals = samples >= GenerateCandidatesJob.ProposalCount + 4;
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
            var useCoupled = cfg.wActuatorPayoff > 0f && actuators.AnyActive;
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
                noiseStd = noiseStd,
                noiseKnots = noiseKnots,
                rngSeed = rngSeed,
                sampleCount = samples,
                useProposals = useProposals,
                threatBoost = lastCollisionFraction > 0.30f,
                proposalYaw = proposalYaw,
                proposalTurnOnly = proposalTurnOnly,
            }.Schedule(samples, 1).Complete();

            var evaluator = new EvaluateCandidatesJob
            {
                costInput = costInput,
                initialState = initialState,
                cfg = cfg,
                dynamics = dynamics,
                lastControl = lastControl,
                candidateActions = resultAction,
                useCoupledActuators = useCoupled,
            };

            var winCost = IncumbentElite(sequence, horizon, samples, eliteFraction, evaluator, useProposals, cfg.collisionPenalty, useCoupled);
            if (useCoupled && !math.isnan(enemyYaw))
                winCost = RefineDiscreteAction(sequence, horizon, evaluator, in actuators, winCost);
            return winCost;
        }

        // Pure head-to-head counterfactual comparison on the winning RAW flight tape: eliminates flight-noise
        // bias on discrete keystone, secondary drop, stealth-hold, and charge decisions.
        private float RefineDiscreteAction(Control[] sequence, int horizon, EvaluateCandidatesJob evaluator,
            in ActuatorPack pack, float currentCost)
        {
            var bestAction = LastWinningAction;
            var bestCost = currentCost;
            var primaryIsCharge = pack.primary.active != 0 && pack.primary.chargeTime > 0f;
            var stealthKit = pack.keystone.active != 0 && pack.keystone.exposureScale < 0.05f;
            var currentlyConcealed = stealthKit && pack.keystone.isActiveNow != 0;
            var forceKey = pack.keystone.active != 0 && pack.keystone.forceTrigger != 0;

            void TryAction(CandidateAction trial)
            {
                if (forceKey)
                {
                    trial.keystoneFire = 1;
                    trial.keystoneStep = 0;
                }
                for (var j = 0; j < horizon; j++)
                    result[j] = sequence[j];
                resultAction[0] = trial;
                Evaluate(evaluator, result, resultCost, 1);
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
                primaryStep = 0,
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
                chargeNow.primaryStep = 0;
                TryAction(chargeNow);
            }

            // 3. Ready keystone counterfactual: commit at step 0 vs hold on the same raw flight tape.
            if (!forceKey && pack.keystone.active != 0 && pack.keystone.canTriggerNow != 0)
            {
                var commitKey = baseline;
                commitKey.keystoneFire = 1;
                commitKey.keystoneStep = 0;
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
                commitSec.step0Mask = 0;
                TryAction(commitSec);
            }

            LastWinningAction = bestAction;
            if (bestCost < currentCost)
            {
                var t = LastTelemetry;
                t.winningCost = bestCost;
                LastTelemetry = t;
            }
            return bestCost;
        }

        private static void Evaluate(EvaluateCandidatesJob evaluator,
            NativeArray<Control> rows, NativeArray<float> rowCosts, int count)
        {
            evaluator.candidates = rows;
            evaluator.costs = rowCosts;
            if (count == 1)
            {
                evaluator.Run(1);
                return;
            }
            // Inner batch 1: 51% better worst-frame than 8 when measured.
            evaluator.Schedule(count, 1).Complete();
        }

        // Every contender is scored, so the emitted winner is returned with its own cost.
        private float IncumbentElite(Control[] sequence, int horizon, int samples, float eliteFraction,
            EvaluateCandidatesJob evaluator, bool useProposals, float collisionPenalty, bool useCoupled)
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

            if (bestIndex == 0 || costs[bestIndex] >= incumbentCost)
            {
                lastCollisionFraction = samples > 0 ? collidingCount / (float)samples : 0f;
                for (var j = 0; j < horizon; j++)
                    sequence[j] = candidates[j];
                LastWinningAction = useCoupled ? candidateActions[0] : default;
                RecordTelemetry(SolveWinnerKind.Incumbent, 0, 0, collidingCount,
                    incumbentCost, incumbentCost, costThreshold, incumbentCost, sequence[0]);
                return incumbentCost;
            }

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

            lastCollisionFraction = samples > 0 ? collidingCount / (float)samples : 0f;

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
                Evaluate(evaluator, result, resultCost, 1);
                if (resultCost[0] < costs[bestIndex])
                {
                    for (var j = 0; j < horizon; j++)
                        sequence[j] = result[j];
                    LastWinningAction = useCoupled ? resultAction[0] : default;
                    RecordTelemetry(SolveWinnerKind.EliteMean, -1, counted, collidingCount,
                        incumbentCost, costs[bestIndex], costThreshold, resultCost[0], sequence[0]);
                    return resultCost[0];
                }
            }

            var bestOffset = bestIndex * horizon;
            for (var j = 0; j < horizon; j++)
                sequence[j] = candidates[bestOffset + j];
            LastWinningAction = useCoupled ? bestAction : default;
            var kind = useProposals && bestIndex <= GenerateCandidatesJob.ProposalCount
                ? SolveWinnerKind.Proposal
                : SolveWinnerKind.Sample;
            RecordTelemetry(kind, bestIndex, counted, collidingCount,
                incumbentCost, costs[bestIndex], costThreshold, costs[bestIndex], sequence[0]);
            return costs[bestIndex];
        }

        private void RecordTelemetry(SolveWinnerKind kind, int winnerIndex, int eliteCount, int collidingCandidates,
            float incumbentCost, float bestCandidateCost, float eliteThresholdCost, float winningCost, Control u0)
        {
            const float sat = 0.95f;
            LastTelemetry = new SolveTelemetry
            {
                winnerKind = kind,
                winnerIndex = winnerIndex,
                eliteCount = eliteCount,
                collidingCandidates = collidingCandidates,
                incumbentCost = incumbentCost,
                bestCandidateCost = bestCandidateCost,
                eliteThresholdCost = eliteThresholdCost,
                winningCost = winningCost,
                thrustSaturated = math.abs(u0.thrust) >= sat,
                strafeSaturated = math.abs(u0.strafe) >= sat,
                yawSaturated = math.abs(u0.yawTorque) >= sat,
            };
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

        public CostInput BuildCostInput(float2 velocityReference,
            float2 enemyPos = default, float2 enemyVel = default,
            float enemyYaw = float.NaN, float enemyYawRate = 0f, float projectileSpeed = 0f,
            float2 initialVel = default, IntentSentence sentence = default,
            ReferentSnapshot referent1 = default, ReferentSnapshot referent2 = default,
            ReferentSnapshot referent3 = default, AimReference aimReference = default)
        {
            return new CostInput
            {
                velocityReference = velocityReference,
                obstacles = obstacles,
                obstacleCount = lastObstacleCount,
                enemyPos = enemyPos,
                enemyVel = enemyVel,
                enemyYaw = enemyYaw,
                enemyYawRate = enemyYawRate,
                projectileSpeed = projectileSpeed,
                enemyStates = enemyStates.IsCreated ? enemyStates : default,
                enemyStateCount = enemyStates.IsCreated ? enemyStates.Length : 0,
                initialVel = initialVel,
                sentence = sentence,
                referent1 = referent1,
                referent2 = referent2,
                referent3 = referent3,
                aimReference = aimReference,
                squadPlans = squadPlans.IsCreated ? squadPlans : default,
                squadMateCount = lastSquadMateCount,
                squadPlanHorizon = lastSquadPlanHorizon,
                initialBearingRad = float.NaN,
                coverAsteroids = coverAsteroids.IsCreated ? coverAsteroids : default,
                coverAsteroidCount = coverAsteroidCount,
            };
        }

        internal void CopySquadPlans(in SquadPlanScan scan, in Config cfg)
        {
            if (scan.mates == null || scan.mateCount <= 0 || cfg.horizon <= 0)
            {
                lastSquadMateCount = 0;
                lastSquadPlanHorizon = 0;
                return;
            }

            var stride = math.min(cfg.horizon, Scout.MaxSquadHorizon);
            var maxMates = squadPlans.Length / math.max(stride, 1);
            var mates = math.min(scan.mateCount, maxMates);
            for (var m = 0; m < mates; m++)
            {
                var mate = scan.mates[m];
                var dstRow = m * stride;
                if (mate.predictedStates is { Length: > 0 } states)
                {
                    var lastIdx = states.Length - 1;
                    for (var j = 0; j < stride; j++)
                        squadPlans[dstRow + j] = states[j <= lastIdx ? j : lastIdx].pos;
                }
                else
                {
                    var elapsed = 0f;
                    for (var j = 0; j < stride; j++)
                    {
                        elapsed += cfg.StepDt(j);
                        squadPlans[dstRow + j] = mate.pos + mate.vel * elapsed;
                    }
                }
            }
            lastSquadMateCount = mates;
            lastSquadPlanHorizon = stride;
        }

        internal void ConvertObstacles(AI.Scanning.ObstacleScan scan, bool useObstacles,
            bool multiSphereObstacles, float2 shipPos, ShipId enemyAnchorId)
        {
            if (!allocated)
            {
                lastObstacleCount = 0;
                coverAsteroidCount = 0;
                return;
            }

            var rawCount = (scan.count > 0 && useObstacles) ? scan.count : 0;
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
                        obstacles[written++] = new ObstacleData
                        {
                            position = new float2(lobe.center.x, lobe.center.y),
                            radius = lobe.radius,
                            velocity = new float2(obs.velocity.x, obs.velocity.y),
                            isAsteroid = obs.isAsteroid ? (byte)1 : (byte)0,
                        };
                    }
                }
                else
                {
                    if (written + 1 > obstacles.Length) break;
                    var obsPos = new float2(obs.position.x, obs.position.y);
                    var isEnemyAnchor = !obs.isAsteroid && !obs.isFriendly && hasAnchorId && obs.shipId == enemyAnchorId;
                    // True obstacle radius — the ship footprint lives in the cost evaluation (bank-narrowed hull), not the world geometry.
                    obstacles[written++] = new ObstacleData
                    {
                        position = obsPos,
                        radius = obs.radius,
                        velocity = new float2(obs.velocity.x, obs.velocity.y),
                        isFriendly = obs.isFriendly ? (byte)1 : (byte)0,
                        isAsteroid = obs.isAsteroid ? (byte)1 : (byte)0,
                        isEnemyAnchor = isEnemyAnchor ? (byte)1 : (byte)0,
                    };
                }
            }
            lastObstacleCount = written;
            SelectCoverAsteroids(scan, rawCount, shipPos);
        }

        // Primary circles only. Lobes, ships, and keep-outs are not cover.
        private void SelectCoverAsteroids(in AI.Scanning.ObstacleScan scan, int rawCount, float2 shipPos)
        {
            coverAsteroidCount = 0;
            if (rawCount <= 0 || scan.buffer == null || !coverAsteroids.IsCreated) return;

            for (var i = 0; i < CoverAsteroidCapacity; i++)
                coverGaps[i] = float.PositiveInfinity;

            var count = 0;
            for (var i = 0; i < rawCount; i++)
            {
                var obs = scan.buffer[i];
                if (!obs.isAsteroid) continue;
                var center = new float2(obs.position.x, obs.position.y);
                var gap = math.distance(center, shipPos) - obs.radius;
                InsertNearest(gap, i, coverGaps, coverIndices, ref count);
            }

            for (var k = 0; k < count; k++)
            {
                var obs = scan.buffer[coverIndices[k]];
                coverAsteroids[k] = new ObstacleData
                {
                    position = new float2(obs.position.x, obs.position.y),
                    radius = obs.radius,
                    velocity = new float2(obs.velocity.x, obs.velocity.y),
                    isAsteroid = 1,
                };
            }
            coverAsteroidCount = count;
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
            squadPlans = new NativeArray<float2>(Scout.MaxSquadMates * Scout.MaxSquadHorizon, Allocator.Persistent);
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
