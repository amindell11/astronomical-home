#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using AI;
using AI.Navigation.MPC;
using AI.Scanning;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode.Navigation
{
    /// <summary>Staggered replans, the rocks a plan reads as cover, and the open-space sample count.</summary>
    [Category("MPC")]
    public class MpcRuntimePerfEditModeTests
    {
        private const string VeilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";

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

        [TestCase(1)]
        [TestCase(2)]
        public void StaggeredInterval_SolvesAnEvenShareOfTheWaveEachTick_AndPlaysThePlan(int interval)
        {
            var settings = Settings(interval, samples: 8, open: 0);
            // Three of these seeds solve on even ticks and three on odd ones.
            var ids = new[] { 3, 4, 5, 6, 7, 8 };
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
                    var phase = Navigator.StaggerPhase(new SeedScope(ids[i]), interval);
                    Assert.That(did, Is.EqualTo(phase == tick % interval),
                        $"ship {ids[i]} phase {phase} on tick {tick}");
                }
                Assert.That(solved, Is.EqualTo(tick == 0 ? ids.Length : ids.Length / interval));
            }
        }

        [Test]
        public void SkippedTick_TurnsTheNoseAfterACrossingTarget_AndKeepsFlyingThePlan()
        {
            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<MpcSettings>(VeilPath));
            created.Add(settings);
            settings.solveIntervalTicks = 2;
            var nav = NewNav(settings, id: 3);
            lastStatus.Dynamics = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath).ResolveStats().Dynamics;
            nav.SetVelocityReference(new Vector2(12f, 0f));
            nav.sentence = new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } };
            nav.StaggerTickOverride = 0;
            for (var i = 0; i < 10; i++)
                nav.ComputeCommand(new AimReference(0.4f, 0f));
            var solves = nav.mpc.SolveCount;

            nav.StaggerTickOverride = 1;
            var targetOnTheLeft = nav.ComputeCommand(new AimReference(0.4f, 0f));
            var targetOnTheRight = nav.ComputeCommand(new AimReference(-0.4f, 0f));
            Assert.That(nav.mpc.SolveCount, Is.EqualTo(solves), "test premise: neither tick solves");
            Assert.That(targetOnTheLeft.yawTorque, Is.GreaterThan(0f));
            Assert.That(targetOnTheRight.yawTorque, Is.LessThan(0f));
            Assert.That(targetOnTheLeft.strafe, Is.GreaterThan(0.3f), "it keeps pushing toward the velocity it was told to fly");
        }

        [Test]
        public void Reset_ForcesASolveOffPhase()
        {
            var settings = Settings(interval: 2, samples: 8, open: 0);
            var nav = NewNav(settings, id: 3);
            nav.StaggerTickOverride = 0;
            nav.ComputeCommand(AimReference.None);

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
            var nav = NewNav(settings, id: 3, field);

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
        public void Cover_IsTheFourNearestRocks_NeverAShip()
        {
            var buffer = new[]
            {
                new DetectedObstacle(new Vector3(1f, 0f, 0f), 1.5f, null, isFriendly: true),
                new DetectedObstacle(new Vector3(2f, 0f, 0f), 1f, null),
                Asteroid(new Vector2(0f, 90f), 3f),
                Asteroid(new Vector2(0f, 12f), 3f),
                Asteroid(new Vector2(0f, 70f), 3f),
                Asteroid(new Vector2(0f, 24f), 3f),
                Asteroid(new Vector2(0f, 36f), 3f),
                Asteroid(new Vector2(0f, 48f), 3f),
            };
            using var mpc = new Mpc(Settings(interval: 1, samples: 4, open: 0), Dynamics.Default, 1u);
            var cruise = Cruise(new ObstacleScan(buffer, buffer.Length));
            mpc.Plan(in cruise);

            var picked = new float[mpc.Solver.CoverAsteroidCount];
            for (var i = 0; i < picked.Length; i++)
                picked[i] = mpc.Solver.CoverAsteroids[i].position.y;
            Assert.That(picked, Is.EquivalentTo(new[] { 12f, 24f, 36f, 48f }));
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
            // Unity hands every ship an even id.
            lastStatus = new StubStatus(2 * id);
            nav.Initialize(lastStatus, Dynamics.Default, scout, new SeedScope(id), 0f);
            nav.SetVelocityReference(new Vector2(6f, 0f));
            return nav;
        }

        private static void Rescan(Navigator nav)
        {
            var scout = nav.GetComponent<Scout>();
            typeof(Scout).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(scout, null);
        }

        private static MpcInputs Cruise(ObstacleScan scan) => new()
        {
            kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f),
            dt = 0.02f,
            velocityReference = new float2(6f, 0f),
            enemyYaw = float.NaN,
            obstacleScan = scan,
            enableObstacleAvoidance = true,
        };

        private static DetectedObstacle Asteroid(Vector2 plane, float radius) =>
            new(new Vector3(plane.x, plane.y, 0f), radius, null, isAsteroid: true);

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
