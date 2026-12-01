#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using AI.Formations;
using AI.Jobs;
using AI.Navigation.Flight;
using AI.Navigation.MPC;
using AI.Plays;
using AI.Scanning;
using AI.Strategy;
using Game.Dev;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Tests.EditMode.Navigation
{
    [Category("AI")]
    public class DeterministicFlightEditModeTests
    {
        private static readonly Dynamics BulwarkDynamics = new(
            mass: 215f, forwardAcc: 8100f, reverseAcc: 1800f, maxStrafeAcc: 4800f, minStrafeAcc: 3900f,
            maxSpeed: 21f, maxYawRate: 140f * Mathf.Deg2Rad, yawTorque: 18000f, angularDrag: 3f, linearDrag: 0.3f,
            yawInertia: 215f, shipRadius: 1.5f);

        private MpcSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<MpcSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            if (settings) UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public void ArrivalGuidance_TransitHysteresis_EntersFarAndExitsClose()
        {
            var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var inTransit = false;

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(25f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out var farVel, out var farFaceVel);
            Assert.IsTrue(inTransit, "25u error must enter Transit mode");
            Assert.IsTrue(farFaceVel, "Transit mode must point nose along travel velocity");
            Assert.Greater(farVel.x, 12f, "Far ship must sprint toward its slot");

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(7f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out _, out var midFaceVel);
            Assert.IsTrue(inTransit, "7u sits inside the hysteresis band, so Transit stays latched");
            Assert.IsTrue(midFaceVel);

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(3f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out var closeVel, out var closeFaceVel);
            Assert.IsFalse(inTransit, "3u error must exit Transit back to StationKeep");
            Assert.IsFalse(closeFaceVel, "StationKeep must hold nose on the combat target");
            Assert.Greater(closeVel.x, 2f);
            Assert.Less(closeVel.x, 12f);
        }

        [Test]
        public void ArrivalGuidance_AtSlot_FeedsForwardTargetVelocity()
        {
            var self = new Kinematics(new Vector2(10f, 5f), Vector2.zero, 0f, 0f, 0f);
            var slotVel = new Vector2(-4f, 6f);
            var inTransit = false;

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(10f, 5f), slotVel,
                hasAimTarget: true, ref inTransit, out var desiredVel, out _);

            Assert.AreEqual(slotVel.x, desiredVel.x, 1e-4f);
            Assert.AreEqual(slotVel.y, desiredVel.y, 1e-4f);
        }

        [Test]
        public void VelocityAvoidance_ClearSpace_ReturnsDesiredUntouched()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(30f, 0f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);
            var desired = new Vector2(0f, 12f);

            var safe = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding);

            Assert.IsFalse(avoiding);
            Assert.AreEqual(desired.x, safe.x, 1e-4f);
            Assert.AreEqual(desired.y, safe.y, 1e-4f);
        }

        [Test]
        public void VelocityAvoidance_HeadOnObstacle_DeflectsAndCommitsToOneSide()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(0f, 10f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);
            var desired = new Vector2(0f, 12f);

            var first = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding1);
            var second = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding2);

            Assert.IsTrue(avoiding1);
            Assert.IsTrue(avoiding2);
            Assert.Greater(Mathf.Abs(first.x), 2f, "Head-on rock must deflect laterally");
            Assert.AreEqual(Mathf.Sign(first.x), Mathf.Sign(second.x),
                "Side commitment hysteresis must keep the same dodge side");
        }

        [Test]
        public void VelocityAvoidance_PenetratingObstacle_SteersOutward()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(new Vector2(0f, 0f), Vector2.zero, 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(0f, 2f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);

            var safe = avoidance.Resolve(in self, in BulwarkDynamics, new Vector2(0f, 8f), in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding);

            Assert.IsTrue(avoiding);
            Assert.Less(safe.y, 0f, "Ship inside rock safety radius must move outward away from rock center");
        }

        [Test]
        public void FlightAutopilot_SteadyCruise_CompensatesLinearDrag()
        {
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var cmd = FlightAutopilot.Compute(in self, in BulwarkDynamics, new Vector2(0f, 10f),
                new AimReference(0f, 0f), settings);

            var expectedThrust = (BulwarkDynamics.linearDrag * 10f * BulwarkDynamics.mass) / BulwarkDynamics.forwardAcc;
            Assert.AreEqual(expectedThrust, cmd.thrust, 1e-3f);
            Assert.AreEqual(0f, cmd.strafe, 1e-3f);
            Assert.AreEqual(0f, cmd.yawTorque, 1e-3f);
        }

        [Test]
        public void FormationStation_IncludesLocalVelocity_AndIgnoresShapeTeleports()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            var station = new FormationStation(frame, Vector2.zero);

            station.MoveTo(new Vector2(10f, 0f), 1.0f);
            station.MoveTo(new Vector2(10.5f, 0f), 1.1f);
            var swinging = station.Snapshot(1.1f);
            Assert.AreEqual(5f, swinging.vel.x, 1e-3f, "Continuous local motion must feed into snapshot velocity");
            Assert.AreEqual(0f, swinging.vel.y, 1e-3f);

            // Discontinuous shape teleport (20u in 0.02s = 1000 u/s) must not inject a spike.
            station.MoveTo(new Vector2(-10f, 0f), 1.12f);
            var teleported = station.Snapshot(1.12f);
            Assert.AreEqual(0f, teleported.vel.x, 1e-3f);
            Assert.AreEqual(0f, teleported.vel.y, 1e-3f);
        }

        [Test]
        public void BlindFlightTrial_DrawsBalancedPairs_AndWritesJsonlLog()
        {
            var dir = Path.Combine(Path.GetTempPath(), "blind-trial-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var prevSelection = FlightControllerPolicy.Selection;
            try
            {
                var trial = new BlindFlightTrial(Path.Combine(dir, "run-records.jsonl"), seed: 7);
                var arms = new List<FlightControllerOverride>();
                for (var i = 0; i < 6; i++)
                {
                    var arm = trial.BeginRun();
                    arms.Add(arm);
                    Assert.AreEqual(arm, FlightControllerPolicy.Selection);
                    Assert.IsTrue(trial.RecordRun(DateTime.UtcNow, "died", 1, 5, 60f, new[] { "bastion" }));
                }

                for (var pair = 0; pair < 6; pair += 2)
                {
                    Assert.AreNotEqual(arms[pair], arms[pair + 1],
                        $"Pair {pair / 2} must contain one of each controller arm");
                }

                var lines = File.ReadAllLines(trial.LogPath);
                Assert.AreEqual(6, lines.Length);
                var parsed = JsonUtility.FromJson<BlindTrialRow>(lines[0]);
                Assert.AreEqual(1, parsed.runNumber);
                Assert.AreEqual("died", parsed.outcome);
                Assert.IsTrue(parsed.arm == "auto" || parsed.arm == "mpc");
            }
            finally
            {
                FlightControllerPolicy.Selection = prevSelection;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void NavObjective_StationUsesDeterministic_CombatAndLastSeenUseMpc()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            var station = new FormationStation(frame, Vector2.zero);
            var target = new ShipId(42);

            var stationDecision = HoldStation.Fly(target, station, 1f, 0.1f, 0.3f, engages: true);
            var planarObjective = NavObjective.Planar(new Vector2(5f, 0f));
            var lastSeenObjective = NavObjective.LastSeen(target);

            Assert.AreEqual(FlightControllerMode.Deterministic, stationDecision.nav.controller);
            Assert.AreEqual(FlightControllerMode.Mpc, planarObjective.controller);
            Assert.AreEqual(FlightControllerMode.Mpc, lastSeenObjective.controller);
        }

        [Test]
        public void PlayRun_ShattersIntoBrawl_WhenPlayerSlipsBehindFrame_ThenRallies()
        {
            var rivalGo = new GameObject("Rival");
            var minionGo = new GameObject("Minion");
            var targetGo = new GameObject("Target");
            var wall = ScriptableObject.CreateInstance<ShieldWall>();
            wall.brawlSeconds = 4f;
            wall.minMinions = 1;
            try
            {
                var rival = rivalGo.AddComponent<Ship>();
                var minion = minionGo.AddComponent<Ship>();
                var target = targetGo.AddComponent<Ship>();
                var run = new PlayRun(rival, new WavePlay[] { wall }, new System.Random(1));
                run.Join(minion);

                var rivalPose = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
                var inFront = new Kinematics(new Vector2(0f, 25f), Vector2.zero, 0f, 0f, 0f);
                run.Advance(rivalPose, inFront, 0f, 15f);
                Assert.AreEqual(PlayStage.Imposing, run.Stage);

                var movement = minion.GetComponent<global::Ships.Movement.MovementController>();
                typeof(Ship).GetProperty(nameof(Ship.Movement)).SetValue(minion, movement);
                var stationPose = new Kinematics(run.SlotPoint(1, rivalPose, inFront, 0f), Vector2.zero, 0f, 0f, 0f);
                movement.Initialize(null, () => stationPose, null, null, new global::Ships.Status.StatusEffects());
                run.Advance(rivalPose, inFront, 0.2f, 15f);
                Assert.AreEqual(PlayStage.Imposing, run.Stage);

                // After assembly and grace, the player slips behind the frame.
                var behind = new Kinematics(new Vector2(0f, -10f), Vector2.zero, 0f, 0f, 0f);
                run.Advance(rivalPose, behind, 4f, 15f);
                Assert.AreEqual(PlayStage.Brawl, run.Stage);
                Assert.IsNull(run.JobFor(minion, rivalPose, target, true, 10f, 15f, 4f),
                    "Brawl stage yields null jobs so ships fight free on MPC");

                run.Advance(rivalPose, inFront, 8.5f, 15f);
                Assert.AreEqual(PlayStage.Imposing, run.Stage, "After brawlSeconds the wave rallies back to Imposing");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rivalGo);
                UnityEngine.Object.DestroyImmediate(minionGo);
                UnityEngine.Object.DestroyImmediate(targetGo);
                UnityEngine.Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void VelocityAvoidance_StoppedShip_IncomingMovingObstacle_EscapesBeforePenetration()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var incoming = new DetectedObstacle(new Vector3(0f, 9f, 0f), 2f, null, new Vector2(0f, -10f));
            var scan = new ObstacleScan(new[] { incoming }, 1);

            var safe = avoidance.Resolve(in self, in BulwarkDynamics, Vector2.zero, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding);

            Assert.IsTrue(avoiding, "Stopped ship in path of an incoming obstacle must evade before penetration");
            Assert.Greater(Mathf.Abs(safe.x), 2f, "Must sidestep laterally out of the incoming obstacle corridor");
        }

        [Test]
        public void MpcStretchedHorizon_AndTurnAndBurnProposal_WorkAsDesigned()
        {
            settings.horizonSeconds = 1.7f;
            settings.rolloutDt = 0.1f;
            settings.horizonStretch = 2f;
            var cfg = settings.ToConfig();

            var totalTime = 0f;
            for (var i = 0; i < cfg.horizon; i++)
                totalTime += cfg.StepDt(i);
            Assert.Greater(totalTime, 2.5f, "Stretched 17-step horizon must exceed 2.5 s lookahead");
            Assert.AreEqual(0.1f, cfg.StepDt(0), 1e-4f);
            Assert.AreEqual(0.2f, cfg.StepDt(cfg.horizon - 1), 1e-4f);

            var warmStart = new NativeArray<Control>(cfg.horizon, Allocator.TempJob);
            var candidates = new NativeArray<Control>(12 * cfg.horizon, Allocator.TempJob);
            try
            {
                new GenerateCandidatesJob
                {
                    warmStart = warmStart,
                    candidates = candidates,
                    horizon = cfg.horizon,
                    noiseStd = 0.75f,
                    noiseKnots = 5,
                    rngSeed = 1u,
                    useProposals = true,
                    initialYaw = 0f,
                    initialYawRate = 0f,
                    initialVel = float2.zero,
                    proposalYaw = math.PI, // 180 deg behind
                    proposalMaxYawRate = BulwarkDynamics.maxYawRate,
                    proposalYawTorque = BulwarkDynamics.yawTorque,
                    proposalYawInertia = BulwarkDynamics.yawInertia,
                    proposalAngularDrag = BulwarkDynamics.angularDrag,
                    stepDt = 0.1f,
                    horizonStretch = 2f,
                }.Schedule(12, 1).Complete();

                // Candidate 1 starts turning immediately (torque sized for inertia + dt) and burns forward once aligned.
                var firstStep = candidates[1 * cfg.horizon];
                var lateStep = candidates[1 * cfg.horizon + cfg.horizon - 1];
                Assert.Greater(math.abs(firstStep.yawTorque), 0.3f, "Turn-and-burn proposal must apply strong initial yaw");
                Assert.Greater(lateStep.thrust, 0.9f, "Turn-and-burn proposal must burn main thrust once turned");

                // With NaN proposalYaw, candidate 1 must NOT duplicate candidate 4 (right dodge).
                new GenerateCandidatesJob
                {
                    warmStart = warmStart,
                    candidates = candidates,
                    horizon = cfg.horizon,
                    noiseStd = 0.75f,
                    noiseKnots = 5,
                    rngSeed = 1u,
                    useProposals = true,
                    initialYaw = 0f,
                    initialVel = float2.zero,
                    proposalYaw = float.NaN,
                    stepDt = 0.1f,
                    horizonStretch = 2f,
                }.Schedule(12, 1).Complete();
                Assert.AreNotEqual(candidates[4 * cfg.horizon].strafe, candidates[1 * cfg.horizon].strafe,
                    "NaN proposalYaw must not duplicate candidate 4");
            }
            finally
            {
                warmStart.Dispose();
                candidates.Dispose();
            }
        }

        [Test]
        public void MpcStretchedHorizon_TimeResampleWarmStart_PreservesFeatureTime()
        {
            settings.horizonSeconds = 1.7f;
            settings.rolloutDt = 0.1f;
            settings.horizonStretch = 2f;

            using var mpc = new Mpc(settings, BulwarkDynamics, 1u);
            var cfg = mpc.Config;
            // Place an interior pulse at slot N-2 (leaving tail slot N-1 at 0 so ZOH tail-hold does not fill behind it).
            var pulseSlot = cfg.horizon - 2;
            var pulseStart = 0f;
            for (var i = 0; i < pulseSlot; i++) pulseStart += cfg.StepDt(i);

            // Exact single-shot shift by 1.4s leaves slot 0 untouched (old index shift would have landed slot 15 near slot 1).
            mpc.BestSequence[pulseSlot] = new Control { thrust = 1f };
            mpc.ShiftWarmStartByTime(1.4f);
            Assert.AreEqual(0f, mpc.BestSequence[0].thrust, 1e-5f,
                $"Single 1.4s shift of pulse at {pulseStart:F2}s must not reach slot 0");

            // Repeated 50 Hz ticks over 1.4s keep slot 0 low and peak near pulseStart - 1.4s (~0.75s).
            Array.Clear(mpc.BestSequence, 0, cfg.horizon);
            mpc.BestSequence[pulseSlot] = new Control { thrust = 1f };
            for (var tick = 0; tick < 70; tick++)
                mpc.ShiftWarmStartByTime(0.02f);

            Assert.Less(mpc.BestSequence[0].thrust, 0.15f,
                $"Stretched warm-start pulse at {pulseStart:F2}s must not reach slot 0 after only 1.4s");

            var peakIdx = 0;
            for (var i = 1; i < cfg.horizon; i++)
                if (mpc.BestSequence[i].thrust > mpc.BestSequence[peakIdx].thrust) peakIdx = i;
            var peakTime = 0f;
            for (var i = 0; i < peakIdx; i++) peakTime += cfg.StepDt(i);
            Assert.That(peakTime, Is.InRange(0.45f, 1.05f),
                $"Shifted pulse peak should sit near {pulseStart - 1.4f:F2}s, got {peakTime:F2}s (slot {peakIdx})");
        }

        [Test]
        public void MpcTelemetry_CapturesWinnerAndBaselineSweep()
        {
            var prodSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<MpcSettings>(
                "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset");
            var ship = UnityEditor.AssetDatabase.LoadAssetAtPath<Ship>(
                "Assets/Prefabs/Ships/Vanguard.prefab");
            Assert.IsNotNull(prodSettings);
            Assert.IsNotNull(ship);
            var dyn = ship.ResolveStats().Dynamics;

            // Log exact Vanguard dynamics for offline simulator calibration.
            Debug.Log($"MPC_CALIB_DYN mass={dyn.mass} fwd={dyn.forwardAcc} rev={dyn.reverseAcc} " +
                      $"strafeMax={dyn.maxStrafeAcc} strafeMin={dyn.minStrafeAcc} maxSpeed={dyn.maxSpeed} " +
                      $"maxYawRate={dyn.maxYawRate} yawTorque={dyn.yawTorque} yawInertia={dyn.yawInertia} " +
                      $"linDrag={dyn.linearDrag} angDrag={dyn.angularDrag} radius={dyn.shipRadius} " +
                      $"maxBank={dyn.maxBankAngleRad} bankDamp={dyn.bankDamping}");

            RunBaselineScenario("open_dogfight", prodSettings, dyn, rockCount: 0, rearStart: false);
            RunBaselineScenario("asteroid_weave", prodSettings, dyn, rockCount: 8, rearStart: false);
            RunBaselineScenario("rear_reversal", prodSettings, dyn, rockCount: 4, rearStart: true);
        }

        private static void RunBaselineScenario(string name, MpcSettings prodSettings, Dynamics dyn,
            int rockCount, bool rearStart)
        {
            using var mpc = new Mpc(prodSettings, dyn, 42u);
            var rocks = new DetectedObstacle[rockCount];
            var rng = new System.Random(101);
            for (var r = 0; r < rockCount; r++)
            {
                var rx = (float)(rng.NextDouble() * 30.0 - 15.0);
                var ry = (float)(rng.NextDouble() * 30.0 - 5.0);
                rocks[r] = new DetectedObstacle(new Vector3(rx, ry, 0f), 2.5f, null);
            }
            var scan = rockCount > 0 ? new ObstacleScan(rocks, rockCount) : default;

            var state = new State
            {
                pos = float2.zero,
                vel = rearStart ? new float2(0f, 10f) : float2.zero,
                yaw = rearStart ? math.PI : 0f,
                yawRate = 0f,
            };
            var enemyPos = new float2(0f, 24f);
            var enemyVel = new float2(8f, 0f);
            var sentence = default(IntentSentence);
            sentence.aim = new AimSlot { armed = true, referent = 0, weight = 1f };
            sentence.vel = new VelSlot { armed = true, referent = 0, frame = ReferentFrame.Position, radialSpeed = 6f, tangentialSpeed = 7f, weight = 0.8f };
            sentence.pos = new PosSlot { armed = true, referent = 0, frame = ReferentFrame.Position, setpoint = 16f, weight = 0.6f };

            const int ticks = 250; // 5.0 s at 50 Hz
            const float dt = 0.02f;
            int winInc = 0, winProp = 0, winSample = 0, winMean = 0;
            int satT = 0, satS = 0, satY = 0;
            int collisions = 0;
            double costSum = 0;
            double collidingCandSum = 0;

            for (var t = 0; t < ticks; t++)
            {
                // Enemy jinks sinusoidally so dogfight stays lively.
                var time = t * dt;
                enemyVel = new float2(math.cos(time * 1.1f) * 9f, math.sin(time * 0.7f) * 5f);
                enemyPos += enemyVel * dt;

                var inputs = new MpcInputs
                {
                    kinematics = new Kinematics(new Vector2(state.pos.x, state.pos.y),
                        new Vector2(state.vel.x, state.vel.y), state.yaw * Mathf.Rad2Deg,
                        state.yawRate * Mathf.Rad2Deg, 0f),
                    dt = dt,
                    velocityReference = new float2(float.NaN, float.NaN),
                    facingRad = float.NaN,
                    enemyPos = enemyPos,
                    enemyVel = enemyVel,
                    enemyYaw = math.atan2(-enemyVel.x, enemyVel.y),
                    enemyYawRate = 0f,
                    enemyDynamics = dyn,
                    projectileSpeed = 60f,
                    sentence = sentence,
                    obstacleScan = scan,
                    enableObstacleAvoidance = rockCount > 0,
                };

                var res = mpc.Plan(in inputs);
                var tel = mpc.LastTelemetry;
                switch (tel.winnerKind)
                {
                    case SolveWinnerKind.Incumbent: winInc++; break;
                    case SolveWinnerKind.Proposal: winProp++; break;
                    case SolveWinnerKind.Sample: winSample++; break;
                    case SolveWinnerKind.EliteMean: winMean++; break;
                }
                if (tel.thrustSaturated) satT++;
                if (tel.strafeSaturated) satS++;
                if (tel.yawSaturated) satY++;
                costSum += tel.winningCost;
                collidingCandSum += tel.collidingCandidates;

                state = Model.Step(state, new Control { thrust = res.thrust, strafe = res.strafe, yawTorque = res.yawTorque },
                    mpc.Config, dyn, dt);
                for (var r = 0; r < rockCount; r++)
                {
                    var d = math.distance(state.pos, new float2(rocks[r].position.x, rocks[r].position.y));
                    if (d < rocks[r].radius + dyn.shipRadius) { collisions++; break; }
                }
            }

            Debug.Log($"MPC_TELEM scenario={name} ticks={ticks} win_inc={winInc} win_prop={winProp} " +
                      $"win_sample={winSample} win_mean={winMean} satT={satT} satS={satS} satY={satY} " +
                      $"avgCost={costSum / ticks:F2} avgCollCand={collidingCandSum / ticks:F1} hullHits={collisions}");
            Assert.Greater(winInc + winProp + winSample + winMean, 0);
        }
    }
}
#endif
