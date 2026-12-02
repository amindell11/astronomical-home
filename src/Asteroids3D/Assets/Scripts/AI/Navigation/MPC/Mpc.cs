using System;
using AI.Scanning;
using Movement;
using Ships.Registry;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation.MPC
{
    /// <summary>Everything the MPC solver needs for one tick, assembled by the Navigator.</summary>
    public struct MpcInputs
    {
        public Kinematics kinematics;
        public float dt;               // sim seconds since the previous solve; drives the Fractional plan shift
        public float2 velocityReference;   // commanded planar velocity
        public float facingRad;            // NaN = no facing override
        public float2 enemyPos;
        public float2 enemyVel;
        public float enemyYaw;
        public float enemyYawRate;
        public Dynamics enemyDynamics;
        public float projectileSpeed;
        public IntentSentence sentence;
        public ReferentSnapshot referent1;
        public ReferentSnapshot referent2;
        public ReferentSnapshot referent3;
        public AimReference aimReference;   // live only while the aim servo owns yaw
        public ObstacleScan obstacleScan;
        public SquadPlanScan squadPlans;
        public float hurtFraction;
        public bool enableObstacleAvoidance;
        public ActuatorPack actuators;
        public ShipId enemyAnchorId;
    }

    /// <summary>The control output of a single MPC solve.</summary>
    public struct MpcResult
    {
        public float thrust;
        public float strafe;
        public float yawTorque;
        public float cost;
        public byte actuatorControlled;
        public byte engagePrimary;
        public byte engageSecondary;
        public byte triggerKeystone;
    }

    /// <summary>Model-predictive control solver owning the rollout buffers, warm-start, and per-tick config refresh. The <see cref="Navigator"/> drives it via <see cref="Plan"/>, and via <see cref="Playback"/> on ticks that keep the last plan. It knows nothing of intents or the component graph.</summary>
    public class Mpc : IDisposable
    {
        private readonly MpcSettings settings;
        private Dynamics dynamics;
        private readonly SolverBuffers solver;

        private Config config;
        private Control[] bestSequence;
        private Control[] shiftScratch;
        private State[] predictedStates;
        private Control lastControl;
        private float lastBestCost;
        private State lastInitialState;
        private CandidateAction warmStartAction;
        private float actionShiftAccum;
        private byte lastActuatorControlled;
        private byte lastEngagePrimary;
        private byte lastEngageSecondary;
        public bool HasPredictedStates { get; private set; }
        public int SolveCount { get; private set; }

        internal const float OpenSpaceClearance = 12f;

        public Mpc(MpcSettings settings, Dynamics dynamics, uint seed)
        {
            this.settings = settings;
            this.dynamics = dynamics;

            config = settings.ToConfig();
            config.ApplyDynamics(in dynamics);
            bestSequence = new Control[config.horizon];
            shiftScratch = new Control[config.horizon];
            predictedStates = new State[config.horizon];
            solver = new SolverBuffers(seed);
        }

        /// <summary>Swaps the motion model the next plan uses, for a ship whose limits change in flight.</summary>
        public void SetDynamics(in Dynamics live) => dynamics = live;

        /// <summary>Seeds the warm start from live flight controls when handing a ship back from deterministic flight.</summary>
        public void SeedWarmStart(in Ships.Command.FlightInput live)
        {
            var c = new Control { thrust = live.thrust, strafe = live.strafe, yawTorque = live.yawTorque };
            for (var i = 0; i < bestSequence.Length; i++)
                bestSequence[i] = c;
            lastControl = c;
            warmStartAction = default;
            actionShiftAccum = 0f;
            lastActuatorControlled = 0;
            lastEngagePrimary = 0;
            lastEngageSecondary = 0;
        }

        public MpcResult Plan(in MpcInputs inputs)
        {
            SolveCount++;
            var mpcState = ToMpcState(inputs.kinematics);
            RefreshConfig(in inputs);
            ApplyErrorRelativePosWidth(in inputs, mpcState);
            lastInitialState = mpcState;

            // Slide the warm start's time origin forward by dt so its plan clock tracks sim time at solve rate.
            ShiftWarmStartByTime(inputs.dt);
            ShiftWarmStartAction(inputs.dt);

            var sampleCount = SelectSampleCount(mpcState.pos, inputs.obstacleScan);
            using (EditorProfilingScope.Begin("MPC.Mpc.Solve"))
            {
                lastBestCost = solver.Solve(mpcState, bestSequence,
                    config, dynamics,
                    inputs.obstacleScan, inputs.enableObstacleAvoidance, settings.multiSphereObstacles,
                    inputs.velocityReference,
                    inputs.enemyPos, inputs.enemyVel, inputs.enemyYaw, inputs.enemyYawRate,
                    inputs.enemyDynamics, inputs.projectileSpeed, inputs.sentence, inputs.aimReference,
                    inputs.referent1, inputs.referent2, inputs.referent3,
                    sampleCount, settings.noiseStd, settings.noiseKnots, lastControl,
                    settings.eliteFraction, inputs.squadPlans, inputs.hurtFraction,
                    sampleCapacity: settings.samples,
                    actuators: inputs.actuators,
                    warmStartAction: warmStartAction,
                    enemyAnchorId: inputs.enemyAnchorId);
            }

            warmStartAction = solver.LastWinningAction;
            actionShiftAccum = 0f;
            UpdatePredictedStates(mpcState, in inputs, out var step0Applied);
            lastControl = step0Applied;

            var controlled = (byte)(solver.LastActuatorControlled ? 1 : 0);
            var mask = warmStartAction.step0Mask;
            lastActuatorControlled = controlled;
            lastEngagePrimary = (byte)((mask & CandidateAction.Step0PrimaryBit) != 0 ? 1 : 0);
            lastEngageSecondary = (byte)((mask & CandidateAction.Step0SecondaryBit) != 0 ? 1 : 0);
            var triggerKeystone = (byte)((mask & CandidateAction.Step0KeystoneBit) != 0 ? 1 : 0);

            // Consume spent step-0 one-shot triggers so the next warm-start doesn't re-request them.
            if (lastEngageSecondary != 0 && warmStartAction.secondaryStep == 0)
                warmStartAction.secondaryFire = 0;
            if (triggerKeystone != 0 && warmStartAction.keystoneStep == 0)
                warmStartAction.keystoneFire = 0;

            return new MpcResult
            {
                thrust = step0Applied.thrust,
                strafe = step0Applied.strafe,
                yawTorque = step0Applied.yawTorque,
                cost = lastBestCost,
                actuatorControlled = controlled,
                engagePrimary = lastEngagePrimary,
                engageSecondary = lastEngageSecondary,
                triggerKeystone = triggerKeystone,
            };
        }

        /// <summary>Advances the last plan by <paramref name="inputs"/>.dt and emits its current control. Does not solve.</summary>
        public MpcResult Playback(in MpcInputs inputs)
        {
            var mpcState = ToMpcState(inputs.kinematics);
            config.ApplyDynamics(in dynamics);
            ShiftWarmStartByTime(inputs.dt);
            ShiftWarmStartAction(inputs.dt);
            UpdatePredictedStates(mpcState, in inputs, out var step0Applied);
            lastInitialState = mpcState;
            lastControl = step0Applied;
            return new MpcResult
            {
                thrust = step0Applied.thrust,
                strafe = step0Applied.strafe,
                yawTorque = step0Applied.yawTorque,
                cost = lastBestCost,
                actuatorControlled = lastActuatorControlled,
                engagePrimary = lastEngagePrimary,
                engageSecondary = 0,
                triggerKeystone = 0,
            };
        }

        private void ShiftWarmStartAction(float dt)
        {
            if (dt <= 0f) return;
            actionShiftAccum += dt;
            var wholeSteps = 0;
            var horizon = math.max(1, config.horizon);
            while (wholeSteps < horizon)
            {
                var stepDt = math.max(config.StepDt(wholeSteps), 0.02f);
                if (actionShiftAccum < stepDt) break;
                actionShiftAccum -= stepDt;
                wholeSteps++;
            }
            if (wholeSteps > 0)
                warmStartAction = warmStartAction.ShiftSteps(wholeSteps);
        }

        internal static int SelectSampleCount(int samples, int openSpaceSamples, float lastCollisionFraction, float nearestClearance)
        {
            if (openSpaceSamples <= 0 || openSpaceSamples >= samples) return samples;
            if (lastCollisionFraction > 0f) return samples;
            if (nearestClearance <= OpenSpaceClearance) return samples;
            return openSpaceSamples;
        }

        private int SelectSampleCount(float2 shipPos, in ObstacleScan scan)
        {
            var nearest = NearestClearance(scan, shipPos, dynamics.shipRadius);
            return SelectSampleCount(settings.samples, settings.openSpaceSamples, solver.LastCollisionFraction, nearest);
        }

        internal static float NearestClearance(in ObstacleScan scan, float2 shipPos, float shipRadius)
        {
            if (scan.buffer == null || scan.count <= 0) return float.PositiveInfinity;
            var best = float.PositiveInfinity;
            for (var i = 0; i < scan.count; i++)
            {
                var obs = scan.buffer[i];
                best = math.min(best, Clearance(shipPos, new float2(obs.position.x, obs.position.y), obs.radius, shipRadius));
                for (var k = 0; k < obs.lobeCount; k++)
                {
                    var lobe = obs.Lobe(k);
                    best = math.min(best, Clearance(shipPos, new float2(lobe.center.x, lobe.center.y), lobe.radius, shipRadius));
                }
            }
            return best;
        }

        private static float Clearance(float2 shipPos, float2 center, float radius, float shipRadius)
            => math.distance(shipPos, center) - radius - shipRadius;

        private static State ToMpcState(Kinematics kin) => new()
        {
            pos = new float2(kin.pos.x, kin.pos.y),
            vel = new float2(kin.vel.x, kin.vel.y),
            yaw = kin.yaw * Mathf.Deg2Rad,
            yawRate = kin.yawRate * Mathf.Deg2Rad
        };

        internal void ShiftWarmStartByTime(float dt)
        {
            if (dt <= 0f || bestSequence.Length <= 1) return;

            if (config.horizonStretch <= 1f)
            {
                var remaining = dt;
                while (remaining >= settings.rolloutDt)
                {
                    ShiftSequenceForward();
                    remaining -= settings.rolloutDt;
                }
                FractionalShift(remaining / settings.rolloutDt);
                return;
            }

            // Exact ZOH time resample over stretched step intervals: new[i] averages old slots overlapping [t_i + dt, t_{i+1} + dt].
            var n = bestSequence.Length;
            if (shiftScratch == null || shiftScratch.Length != n)
                shiftScratch = new Control[n];

            var tStart = 0f;
            var oldIdx = 0;
            var oldEnd = config.StepDt(0);

            for (var i = 0; i < n; i++)
            {
                var slotDt = config.StepDt(i);
                var winStart = tStart + dt;
                var winEnd = winStart + slotDt;

                while (oldIdx < n - 1 && oldEnd <= winStart)
                {
                    oldIdx++;
                    oldEnd += config.StepDt(oldIdx);
                }

                var tSum = 0f;
                var sSum = 0f;
                var ySum = 0f;
                var cursor = winStart;
                var k = oldIdx;
                var kEnd = oldEnd;

                while (cursor < winEnd - 1e-6f)
                {
                    var segEnd = k < n - 1 ? math.min(winEnd, kEnd) : winEnd;
                    var span = math.max(0f, segEnd - cursor);
                    var c = bestSequence[k];
                    tSum += c.thrust * span;
                    sSum += c.strafe * span;
                    ySum += c.yawTorque * span;
                    cursor = segEnd;
                    if (k < n - 1 && cursor >= kEnd - 1e-6f)
                    {
                        k++;
                        kEnd += config.StepDt(k);
                    }
                    else
                    {
                        break;
                    }
                }

                var invDt = slotDt > 1e-6f ? 1f / slotDt : 0f;
                shiftScratch[i] = new Control
                {
                    thrust = tSum * invDt,
                    strafe = sSum * invDt,
                    yawTorque = ySum * invDt,
                };
                tStart += slotDt;
            }

            Array.Copy(shiftScratch, bestSequence, n);
        }

        private void ShiftSequenceForward()
        {
            if (bestSequence.Length > 1)
                Array.Copy(bestSequence, 1, bestSequence, 0, bestSequence.Length - 1);
        }

        // A dt-shifted slot spans (1−α) of old slot i plus α of slot i+1; the time-weighted
        // average IS the exact resample of a zero-order-hold plan. Tail slot holds. Repeated
        // application diffuses plan features (binomial blend, mean phase exact); measured
        // immaterial vs a diffusion-free shift on the rig (2026-08-11, PR #389 P1 experiment).
        private void FractionalShift(float alpha)
        {
            if (alpha <= 0f) return;
            for (var i = 0; i < bestSequence.Length - 1; i++)
            {
                var a = bestSequence[i];
                var b = bestSequence[i + 1];
                bestSequence[i] = new Control
                {
                    thrust = math.lerp(a.thrust, b.thrust, alpha),
                    strafe = math.lerp(a.strafe, b.strafe, alpha),
                    yawTorque = math.lerp(a.yawTorque, b.yawTorque, alpha),
                };
            }
        }

        private void UpdatePredictedStates(State initial, in MpcInputs inputs, out Control step0Applied)
        {
            var current = initial;
            step0Applied = bestSequence.Length > 0 ? bestSequence[0] : default;
            var coupled = config.wActuatorPayoff > 0f && inputs.actuators.AnyActive && !math.isnan(inputs.enemyYaw);
            if (!coupled)
            {
                for (var i = 0; i < predictedStates.Length; i++)
                {
                    current = Model.Step(current, bestSequence[i], config, dynamics, config.StepDt(i));
                    predictedStates[i] = current;
                }
                HasPredictedStates = true;
                return;
            }

            var costInput = solver.BuildCostInput(inputs.velocityReference,
                inputs.enemyPos, inputs.enemyVel, inputs.enemyYaw, inputs.enemyYawRate,
                inputs.projectileSpeed, initial.vel, inputs.sentence,
                inputs.referent1, inputs.referent2, inputs.referent3, inputs.aimReference);
            costInput.actuators = inputs.actuators;
            var actState = Actuators.InitRollout(in inputs.actuators, inputs.enemyPos, inputs.enemyVel);
            var prevU = lastControl;
            var stepTime = 0f;
            for (var i = 0; i < predictedStates.Length; i++)
            {
                var stepDt = config.StepDt(i);
                Actuators.StepTransition(ref actState, in warmStartAction, in inputs.actuators,
                    in current, in bestSequence[i], in prevU, in dynamics, in costInput, in config,
                    i, stepTime, stepDt, true, out var next, out var applied, evaluateCosts: false);
                if (i == 0) step0Applied = applied;
                current = next;
                prevU = applied;
                predictedStates[i] = current;
                stepTime += stepDt;
            }
            HasPredictedStates = true;
        }

        // POS width is error-relative per solve: widened from the initial ring error so reach
        // keeps a gradient; posWidth stays the settle floor.
        private void ApplyErrorRelativePosWidth(in MpcInputs inputs, State state)
        {
            var probe = new CostInput
            {
                enemyPos = inputs.enemyPos,
                enemyVel = inputs.enemyVel,
                enemyYaw = inputs.enemyYaw,
                enemyYawRate = inputs.enemyYawRate,
                sentence = inputs.sentence,
                referent1 = inputs.referent1,
                referent2 = inputs.referent2,
            };
            config.posWidth = Cost.EffectivePosWidth(state, in probe, in config, settings.posWidthSlope);
        }

        private void RefreshConfig(in MpcInputs inputs)
        {
            config = settings.ToConfig(inputs.facingRad);
            config.ApplyDynamics(in dynamics);

            if (bestSequence.Length == config.horizon) return;
            bestSequence = new Control[config.horizon];
            shiftScratch = new Control[config.horizon];
            predictedStates = new State[config.horizon];
        }

        public void Dispose() => solver?.Dispose();

        internal MpcSettings Settings => settings;
        internal Dynamics Dynamics => dynamics;
        internal SolverBuffers Solver => solver;
        internal Config Config => config;
        internal Control[] BestSequence => bestSequence;
        internal State[] PredictedStates => predictedStates;
        internal Control LastControl => lastControl;
        internal State LastInitialState => lastInitialState;
        internal float LastBestCost => lastBestCost;
        internal SolveTelemetry LastTelemetry => solver.LastTelemetry;
    }
}
