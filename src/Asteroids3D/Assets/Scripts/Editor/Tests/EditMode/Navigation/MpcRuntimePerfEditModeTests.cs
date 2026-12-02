#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using AI;
using AI.Navigation.Aim;
using AI.Navigation.Flight;
using AI.Navigation.MPC;
using AI.Scanning;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Ships.Registry;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Utils;
using Debug = UnityEngine.Debug;

namespace Tests.EditMode.Navigation
{
    /// <summary>Staggered replans, cover prefilter, and open-space sample count. Agent-pilot settings stay on the every-tick full-sample path.</summary>
    [Category("MPC")]
    public class MpcRuntimePerfEditModeTests
    {
        private const string PilotPath = "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset";
        private const string BastionPath = "Assets/Settings/AI/MPC/MpcSettings_Bastion.asset";
        private const string ShoalPath = "Assets/Settings/AI/MPC/MpcSettings_Shoal.asset";
        private const string VeilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";

        private readonly List<GameObject> hosts = new();
        private readonly List<UnityEngine.Object> created = new();
        private StubStatus lastStatus;
        private float savedFixedDt;

        [SetUp]
        public void SetUp()
        {
            savedFixedDt = Time.fixedDeltaTime;
            if (savedFixedDt < 1e-4f) Time.fixedDeltaTime = 0.02f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.fixedDeltaTime = savedFixedDt;
            for (var i = 0; i < hosts.Count; i++)
                if (hosts[i]) UnityEngine.Object.DestroyImmediate(hosts[i]);
            hosts.Clear();
            for (var i = 0; i < created.Count; i++)
                if (created[i]) UnityEngine.Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void FactionSettings_StaggerAndOpenSamples_PilotStaysEveryTick()
        {
            var pilot = AssetDatabase.LoadAssetAtPath<MpcSettings>(PilotPath);
            var bastion = AssetDatabase.LoadAssetAtPath<MpcSettings>(BastionPath);
            var shoal = AssetDatabase.LoadAssetAtPath<MpcSettings>(ShoalPath);
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(VeilPath);
            Assert.That(pilot.solveIntervalTicks, Is.EqualTo(1));
            Assert.That(pilot.openSpaceSamples, Is.EqualTo(0));
            Assert.That(pilot.samples, Is.EqualTo(128));
            Assert.That(bastion.solveIntervalTicks, Is.EqualTo(2));
            Assert.That(shoal.solveIntervalTicks, Is.EqualTo(2));
            Assert.That(veil.solveIntervalTicks, Is.EqualTo(2));
            Assert.That(bastion.openSpaceSamples, Is.EqualTo(64));
            Assert.That(shoal.openSpaceSamples, Is.EqualTo(64));
            Assert.That(veil.openSpaceSamples, Is.EqualTo(64));
            Assert.That(bastion.openSpaceSamples, Is.LessThan(bastion.samples));
        }

        [Test]
        public void IntervalOne_SolvesEveryTick()
        {
            var settings = Settings(interval: 1, samples: 8, open: 0);
            var nav = NewNav(settings, id: 2);
            for (var tick = 0; tick < 4; tick++)
            {
                nav.StaggerTickOverride = tick;
                nav.ComputeCommand(AimReference.None);
            }
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(4));
        }

        [Test]
        public void StaggeredInterval_SolvesHalfTheWaveEachTick_AndPlaysThePlan()
        {
            var settings = Settings(interval: 2, samples: 8, open: 0);
            var ids = new[] { 2, 3, 4, 5, 6, 7 };
            var fleet = new Navigator[ids.Length];
            for (var i = 0; i < ids.Length; i++)
                fleet[i] = NewNav(settings, ids[i]);

            for (var tick = 0; tick < 9; tick++)
            {
                var solved = 0;
                for (var i = 0; i < fleet.Length; i++)
                {
                    var before = fleet[i].mpc.SolveCount;
                    fleet[i].StaggerTickOverride = tick;
                    var command = fleet[i].ComputeCommand(AimReference.None);
                    var did = fleet[i].mpc.SolveCount > before;
                    if (did) solved++;
                    Assert.That(command.thrust, Is.Not.NaN);
                    if (tick == 0) continue;
                    var phase = Navigator.StaggerPhase(new ShipId(ids[i]), 2);
                    Assert.That(did, Is.EqualTo(phase == tick % 2),
                        $"ship {ids[i]} phase {phase} on tick {tick}");
                }
                Assert.That(solved, Is.EqualTo(tick == 0 ? ids.Length : ids.Length / 2));
            }
        }

        [Test]
        public void SkippedTick_PlaysShiftedControl_AndAimServoStillRuns()
        {
            var settings = Settings(interval: 2, samples: 8, open: 0);
            var nav = NewNav(settings, id: 2);
            lastStatus.Dynamics = ServoDynamics();
            nav.sentence = new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } };
            nav.StaggerTickOverride = 0;
            nav.ComputeCommand(new AimReference(0.4f, 0f));
            var solves = nav.mpc.SolveCount;

            var seq = nav.mpc.BestSequence;
            seq[0] = new Control { thrust = 0.2f, strafe = -0.4f, yawTorque = 0.15f };
            seq[1] = new Control { thrust = 0.8f, strafe = 0.5f, yawTorque = -0.7f };
            var alpha = Time.fixedDeltaTime / settings.rolloutDt;

            nav.StaggerTickOverride = 1;
            var far = nav.ComputeCommand(new AimReference(1.2f, 0f));
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(solves));
            Assert.That(far.thrust, Is.EqualTo(math.lerp(0.2f, 0.8f, alpha)).Within(1e-4f));
            Assert.That(far.strafe, Is.EqualTo(math.lerp(-0.4f, 0.5f, alpha)).Within(1e-4f));
            var kin = lastStatus.Kinematics;
            var dyn = lastStatus.Dynamics;
            var aimFar = new AimReference(1.2f, 0f);
            var servoFar = AimServo.YawTorque(in kin, in aimFar, dyn, settings);
            Assert.That(far.yawTorque, Is.EqualTo(servoFar).Within(1e-4f));

            var aimNear = new AimReference(0.02f, 0f);
            var near = nav.ComputeCommand(aimNear);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(solves));
            var servoNear = AimServo.YawTorque(in kin, in aimNear, dyn, settings);
            Assert.That(near.yawTorque, Is.EqualTo(servoNear).Within(1e-4f));
            Assert.That(near.yawTorque, Is.Not.EqualTo(far.yawTorque));
        }

        [Test]
        public void ResetAndModeSwitch_ForceASolveOffPhase()
        {
            var settings = Settings(interval: 2, samples: 8, open: 0);
            var nav = NewNav(settings, id: 2);
            nav.StaggerTickOverride = 0;
            nav.ComputeCommand(AimReference.None);
            var solves = nav.mpc.SolveCount;

            nav.ControllerOverride = FlightControllerMode.Deterministic;
            nav.StaggerTickOverride = 1;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(solves));

            nav.ControllerOverride = null;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(solves + 1));

            nav.ResetState();
            nav.SetVelocityReference(new Vector2(6f, 0f));
            nav.StaggerTickOverride = 1;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(1), "a fresh solver has no plan, so the off-phase tick solves");
        }

        [Test]
        public void ObstacleThreatAndCollisionFraction_ForceASolveOffPhase()
        {
            var settings = Settings(interval: 2, samples: 16, open: 0);
            var field = new ToggleField();
            var nav = NewNav(settings, id: 2, field);

            nav.StaggerTickOverride = 0;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.Solver.LastCollisionFraction, Is.EqualTo(0f));

            field.items = new[] { new DetectedObstacle(Vector3.zero, 6f, null) };
            Rescan(nav);
            nav.StaggerTickOverride = 1;
            var beforeThreat = nav.mpc.SolveCount;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(beforeThreat + 1));
            Assert.That(nav.mpc.Solver.LastCollisionFraction, Is.GreaterThan(Navigator.CollisionReplanFraction));

            field.items = Array.Empty<DetectedObstacle>();
            Rescan(nav);
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(beforeThreat + 2),
                "the colliding solve still forces the next off-phase tick");
            Assert.That(nav.mpc.Solver.LastCollisionFraction, Is.EqualTo(0f));

            var settled = nav.mpc.SolveCount;
            nav.ComputeCommand(AimReference.None);
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(settled), "open space on an off-phase tick plays the plan");
        }

        [Test]
        public void OpenSpaceSamples_DropFarFromRocks_AndRestoreWhenCloseOrColliding()
        {
            Assert.That(Mpc.SelectSampleCount(128, 0, 0f, 100f), Is.EqualTo(128));
            Assert.That(Mpc.SelectSampleCount(128, 128, 0f, 100f), Is.EqualTo(128));
            Assert.That(Mpc.SelectSampleCount(128, 64, 0.01f, 100f), Is.EqualTo(128));
            Assert.That(Mpc.SelectSampleCount(128, 64, 0f, Mpc.OpenSpaceClearance), Is.EqualTo(128));
            Assert.That(Mpc.SelectSampleCount(128, 64, 0f, Mpc.OpenSpaceClearance + 0.01f), Is.EqualTo(64));

            var settings = Settings(interval: 1, samples: 32, open: 8);
            using var mpc = new Mpc(settings, Dynamics.Default, 1u);
            var open = Cruise(default);
            mpc.Plan(in open);
            Assert.That(mpc.Solver.LastSampleCount, Is.EqualTo(8));

            var nearRocks = new[] { Asteroid(new Vector2(0f, 8f), 2f) };
            var near = Cruise(new ObstacleScan(nearRocks, nearRocks.Length));
            mpc.Plan(in near);
            Assert.That(mpc.Solver.LastSampleCount, Is.EqualTo(32));

            var onTopRocks = new[] { Asteroid(Vector2.zero, 6f) };
            var onTop = Cruise(new ObstacleScan(onTopRocks, onTopRocks.Length));
            mpc.Plan(in onTop);
            Assert.That(mpc.Solver.LastCollisionFraction, Is.GreaterThan(0f));
            mpc.Plan(in open);
            Assert.That(mpc.Solver.LastSampleCount, Is.EqualTo(32));
            Assert.That(mpc.Solver.LastCollisionFraction, Is.EqualTo(0f));
            mpc.Plan(in open);
            Assert.That(mpc.Solver.LastSampleCount, Is.EqualTo(8));
        }

        [Test]
        public void CoverPrefilter_KeepsFourNearestPrimaries_AndMatchesSquadCost()
        {
            var buffer = new[]
            {
                new DetectedObstacle(new Vector3(1f, 0f, 0f), 1.5f, null, isFriendly: true),
                new DetectedObstacle(new Vector3(2f, 0f, 0f), 1f, null),
                Asteroid(new Vector2(0f, 12f), 3f),
                Asteroid(new Vector2(0f, 24f), 3f),
                Asteroid(new Vector2(0f, 36f), 3f),
                Asteroid(new Vector2(0f, 48f), 3f),
                Asteroid(new Vector2(0f, 70f), 3f),
                Asteroid(new Vector2(0f, 90f), 3f),
                new DetectedObstacle(new Vector3(80f, 0f, 0f), 2f, null,
                    new DetectedObstacle.PlaneCircle(new Vector2(3f, 0f), 2f),
                    default, default, lobeCount: 1),
            };

            var settings = Settings(interval: 1, samples: 4, open: 0);
            settings.wSquadCover = 1f;
            settings.multiSphereObstacles = true;
            using var mpc = new Mpc(settings, Dynamics.Default, 1u);
            var scan = new ObstacleScan(buffer, buffer.Length);
            var cruise = Cruise(scan);
            mpc.Plan(in cruise);

            Assert.That(mpc.Solver.CoverAsteroidCount, Is.EqualTo(SolverBuffers.CoverAsteroidCapacity));
            var picked = new float[SolverBuffers.CoverAsteroidCapacity];
            for (var i = 0; i < picked.Length; i++)
            {
                var row = mpc.Solver.CoverAsteroids[i];
                Assert.That(row.isAsteroid, Is.EqualTo((byte)1));
                Assert.That(row.position.x, Is.EqualTo(0f).Within(1e-3f));
                picked[i] = row.position.y;
            }
            Array.Sort(picked);
            var expectY = new[] { 12f, 24f, 36f, 48f };
            for (var i = 0; i < expectY.Length; i++)
                Assert.That(picked[i], Is.EqualTo(expectY[i]).Within(1e-3f));

            var all = new NativeArray<ObstacleData>(6, Allocator.Temp);
            try
            {
                var ys = new[] { 12f, 24f, 36f, 48f, 70f, 90f };
                for (var i = 0; i < ys.Length; i++)
                    all[i] = new ObstacleData { position = new float2(0f, ys[i]), radius = 3f, isAsteroid = 1 };

                var cfg = new Config { wSquadCover = 1f, squadCoverRim = 5.5f, dt = 0.1f, horizon = 4 };
                var state = new State { pos = new float2(0f, 20.5f) };
                var full = new CostInput
                {
                    enemyYaw = 0f,
                    coverAsteroids = all,
                    coverAsteroidCount = all.Length,
                    obstacles = all,
                    obstacleCount = all.Length,
                };
                var ctx = Cost.EvalContext.Create(state, full, cfg, 0);
                var top = full;
                top.coverAsteroids = mpc.Solver.CoverAsteroids;
                top.coverAsteroidCount = mpc.Solver.CoverAsteroidCount;
                Assert.That(Cost.Squad(state, ctx, top, cfg, 0),
                    Is.EqualTo(Cost.Squad(state, ctx, full, cfg, 0)).Within(1e-4f));

                var decoy = new NativeArray<ObstacleData>(1, Allocator.Temp);
                try
                {
                    decoy[0] = new ObstacleData { position = new float2(0f, 200f), radius = 3f, isAsteroid = 1 };
                    var blind = full;
                    blind.coverAsteroids = decoy;
                    blind.coverAsteroidCount = 1;
                    Assert.That(Cost.Squad(state, ctx, blind, cfg, 0), Is.EqualTo(1f).Within(1e-4f),
                        "cover reads the prefiltered list, so a perfect rock left only in the full obstacle buffer does not count");
                    Assert.That(Cost.Squad(state, ctx, top, cfg, 0), Is.LessThan(0.05f));
                }
                finally
                {
                    decoy.Dispose();
                }
            }
            finally
            {
                all.Dispose();
            }
        }

        [Test]
        public void SixShipFrame_RecordsSolveCost()
        {
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(VeilPath);
            var settings = UnityEngine.Object.Instantiate(veil);
            created.Add(settings);
            settings.openSpaceSamples = 0;
            settings.solveIntervalTicks = 1;

            var far = Ring(30, 120f, 4f);
            var near = new[] { Asteroid(new Vector2(0f, 6f), 2f) };
            var fleet = new Mpc[6];
            for (var i = 0; i < fleet.Length; i++)
                fleet[i] = new Mpc(settings, Dynamics.Default, (uint)(i + 1));

            try
            {
                var before = TimeFrame(fleet, 6, Cruise(new ObstacleScan(far, far.Length)), rounds: 4);
                Assert.That(fleet[0].Solver.LastSampleCount, Is.EqualTo(settings.samples));

                settings.openSpaceSamples = 64;
                var open = TimeFrame(fleet, 3, Cruise(new ObstacleScan(far, far.Length)), rounds: 4);
                Assert.That(fleet[0].Solver.LastSampleCount, Is.EqualTo(64));

                var threatened = TimeFrame(fleet, 3, Cruise(new ObstacleScan(near, near.Length)), rounds: 4);
                Assert.That(fleet[0].Solver.LastSampleCount, Is.EqualTo(settings.samples));

                Debug.Log(
                    $"MPC_PERF before_6x{settings.samples}_ms={before:F3} after_open_3x64_ms={open:F3} after_near_3x{settings.samples}_ms={threatened:F3}");
            }
            finally
            {
                for (var i = 0; i < fleet.Length; i++)
                    fleet[i]?.Dispose();
            }
        }

        private static float TimeFrame(Mpc[] fleet, int solvers, MpcInputs inputs, int rounds)
        {
            for (var i = 0; i < solvers; i++)
                fleet[i].Plan(in inputs);
            var sw = Stopwatch.StartNew();
            for (var r = 0; r < rounds; r++)
                for (var i = 0; i < solvers; i++)
                    fleet[i].Plan(in inputs);
            sw.Stop();
            return (float)(sw.Elapsed.TotalMilliseconds / rounds);
        }

        private MpcSettings Settings(int interval, int samples, int open)
        {
            var settings = ScriptableObject.CreateInstance<MpcSettings>();
            created.Add(settings);
            settings.solveIntervalTicks = interval;
            settings.samples = samples;
            settings.openSpaceSamples = open;
            settings.horizonSeconds = 0.4f;
            settings.rolloutDt = 0.1f;
            settings.noiseStd = 0.25f;
            settings.horizonStretch = 2f;
            return settings;
        }

        private Navigator NewNav(MpcSettings settings, int id, ToggleField field = null)
        {
            var host = new GameObject($"mpc-perf-{id}");
            hosts.Add(host);
            var scout = host.AddComponent<Scout>();
            if (field != null)
                scout.Initialize(host.transform, new ShipId(id), Dynamics.Default, null, field, null);
            var nav = host.AddComponent<Navigator>();
            nav.mpcSettings = settings;
            lastStatus = new StubStatus(id);
            nav.Initialize(lastStatus, Dynamics.Default, scout, new SeedScope(id), 0f);
            nav.SetVelocityReference(new Vector2(6f, 0f));
            return nav;
        }

        private static void Rescan(Navigator nav)
        {
            var scout = nav.GetComponent<Scout>();
            typeof(Scout).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(scout, null);
        }

        private static MpcInputs Cruise(ObstacleScan scan) => new()
        {
            kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f),
            dt = 0.02f,
            velocityReference = new float2(6f, 0f),
            facingRad = float.NaN,
            enemyYaw = float.NaN,
            obstacleScan = scan,
            enableObstacleAvoidance = true,
        };

        private static Dynamics ServoDynamics() => new(
            mass: 200f, forwardAcc: 8f, reverseAcc: 4f, maxStrafeAcc: 6f, minStrafeAcc: 4f,
            maxSpeed: 20f, maxYawRate: 4f, yawTorque: 40f, angularDrag: 1f, linearDrag: 0.1f,
            yawInertia: 8f);

        private static DetectedObstacle Asteroid(Vector2 plane, float radius) =>
            new(new Vector3(plane.x, plane.y, 0f), radius, null, isAsteroid: true);

        private static DetectedObstacle[] Ring(int count, float radius, float rockRadius)
        {
            var buffer = new DetectedObstacle[count];
            for (var i = 0; i < count; i++)
            {
                var ang = (math.PI * 2f * i) / count;
                buffer[i] = Asteroid(new Vector2(math.cos(ang) * radius, math.sin(ang) * radius), rockRadius);
            }
            return buffer;
        }

        private sealed class ToggleField : IObstacleField
        {
            public DetectedObstacle[] items = Array.Empty<DetectedObstacle>();

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer)
            {
                var n = math.min(items.Length, buffer?.Length ?? 0);
                for (var i = 0; i < n; i++)
                    buffer[i] = items[i];
                return n;
            }

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) => false;
        }

        private sealed class StubStatus : IShipStatus
        {
            public StubStatus(int id) => Id = new ShipId(id);
            public ShipId Id { get; }
            public Transform Transform => null;
            public Kinematics Kinematics { get; set; }
            public Dynamics Dynamics { get; set; } = Movement.Dynamics.Default;
            public float HealthPct => 1f;
            public float ShieldPct => 1f;
            public bool BoostAvailable => false;
            public float BoostCooldownRemaining => 0f;
            public float BoostCooldownPct => 0f;
            public float MaxSpeed => Dynamics.Default.maxSpeed;
            public float MaxYawRate => Dynamics.Default.maxYawRate;
            public IReadOnlyList<ITrackingMissile> TrackingMissiles => Array.Empty<ITrackingMissile>();
        }
    }
}
#endif
