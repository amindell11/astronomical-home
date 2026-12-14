#if UNITY_EDITOR
using System;
using System.Reflection;
using AI;
using AI.Navigation.MPC;
using AI.Scanning;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Ships.Status;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Pins the decentralized squad cost, the scout's lagged mate plans, and sprint aim relaxation.</summary>
    [Category("MPC")]
    public class SquadMpcEditModeTests
    {
        private NativeArray<float2> plans;
        private NativeArray<ObstacleData> rocks;

        [TearDown]
        public void TearDown()
        {
            if (plans.IsCreated) plans.Dispose();
            if (rocks.IsCreated) rocks.Dispose();
        }

        [Test]
        public void Ring_IsZeroOnTheRadius_AndCurlPullsTheFrontIn()
        {
            var onRing = Squad(At(0f, 20f), Cfg(ring: 1f, radius: 20f));
            var offRing = Squad(At(0f, 29f), Cfg(ring: 1f, radius: 20f));
            Assert.That(onRing, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(offRing, Is.GreaterThan(0.9f));

            var curled = Cfg(ring: 1f, radius: 20f, curl: 6f);
            var enemy = Enemy(vel: new float2(0f, 10f));
            Assert.That(Squad(At(0f, 14f), curled, enemy), Is.EqualTo(0f).Within(1e-3f),
                "positive curl seals the escape by pulling the front of the ring in");
            Assert.That(Squad(At(0f, 20f), curled, enemy), Is.GreaterThan(0.3f));

            var yielded = Cfg(ring: 1f, radius: 20f, curl: -6f);
            Assert.That(Squad(At(0f, 26f), yielded, enemy), Is.EqualTo(0f).Within(1e-3f),
                "negative curl yields in front");
            Assert.That(Squad(At(0f, -26f), curled, enemy), Is.EqualTo(0f).Within(1e-3f),
                "positive curl loosens the ring behind the escape");
        }

        [Test]
        public void EngagementRing_WithAnEmptyWeaponSlot_BreathesOnTheOrdnancesReach()
        {
            var cfg = Cfg(radius: 28f);
            var ordnanceOnly = new ActuatorPack
            {
                secondary = new ActuatorSpec
                {
                    active = 1,
                    maxRange = 25f,
                    resourceKind = ResourceKind.Magazine,
                    ammoCount = 1,
                },
                targetRadius = 1.5f,
            };
            var empty = new ActuatorPack { targetRadius = 1.5f };
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in ordnanceOnly), Is.EqualTo(20f).Within(1e-4f),
                "the ring closes to the ordnance's reach");
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in empty), Is.EqualTo(28f),
                "no weapon at all keeps the default ring");
        }

        [Test]
        public void EngagementRing_OfAGunlessTailLayer_ClosesToTheMinesTrigger_UntilItsMineIsOut()
        {
            var cfg = Cfg(radius: 28f);
            var layer = new ActuatorPack
            {
                secondary = new ActuatorSpec
                {
                    active = 1,
                    dropsHazard = 1,
                    maxRange = 25f,
                    hazardRadius = 6f,
                    hazardTriggerRadius = 4f,
                    resourceKind = ResourceKind.Sequential,
                    ammoCount = 1,
                    maxAmmo = 1,
                },
                targetRadius = 1.5f,
            };
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in layer), Is.EqualTo(4f).Within(1e-4f),
                "a ready layer closes to its mine's trigger radius, not its lay range");
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in layer, concealed: true), Is.EqualTo(4f).Within(1e-4f),
                "hidden, it keeps its trigger radius rather than the standoff floor");

            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in layer, primaryStress: 1f, primaryAmmo: 0),
                Is.EqualTo(4f).Within(1e-4f), "a rollout's primary overrides never move an ordnance ring");
            var empty = layer;
            empty.secondary.ammoCount = 0;
            empty.secondary.resourceStress = 1f;
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in empty), Is.EqualTo(28f),
                "an empty rack sends it back out");
            var live = layer;
            live.hazardCount = 1;
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in live), Is.EqualTo(28f),
                "a live mine already out sends it back out");

            var lobber = layer;
            lobber.secondary.projectileSpeed = 25f;
            Assert.That(Cost.EffectiveSquadRingRadius(in cfg, in lobber), Is.EqualTo(20f).Within(1e-4f),
                "a lobbed hazard keeps the lay range ring");
        }

        [Test]
        public void ForwardCurl_ForAReadyTailLayer_FloorsAtTheTriggerRadius()
        {
            var cfg = Cfg(ring: 1f, radius: 28f, curl: 6f);
            var input = Enemy(vel: new float2(0f, 10f));
            input.actuators = new ActuatorPack
            {
                secondary = new ActuatorSpec
                {
                    active = 1,
                    dropsHazard = 1,
                    maxRange = 25f,
                    hazardTriggerRadius = 4f,
                    resourceKind = ResourceKind.Sequential,
                    ammoCount = 1,
                    maxAmmo = 1,
                },
                targetRadius = 1.5f,
            };
            Assert.That(Squad(At(0f, 4f), cfg, input), Is.EqualTo(0f).Within(1e-3f),
                "curl never pushes a ready layer's ring out past its trigger radius");
        }

        [Test]
        public void ForwardCurl_ScalesOnATightRing_AndStaysInsideAReadyWeaponsReach()
        {
            const string veilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(veilPath);
            Assert.IsTrue(veil, veilPath);
            var cfg = veil.ToConfig();
            Assert.That(cfg.squadRingRadius, Is.EqualTo(28f));
            Assert.That(cfg.squadForwardCurl, Is.EqualTo(-5.5f));

            var rippers = new ActuatorPack
            {
                primary = new ActuatorSpec
                {
                    active = 1,
                    maxRange = 18f,
                    resourceKind = ResourceKind.Magazine,
                    ammoCount = 1,
                },
                targetRadius = 1.5f,
            };
            var ripperBase = Cost.EffectiveSquadRingRadius(in cfg, in rippers);
            Assert.That(ripperBase, Is.EqualTo(14.4f).Within(1e-4f));
            var ahead = Cost.CurledSquadRingRadius(in cfg, in rippers, ripperBase, 1f);
            Assert.That(ahead, Is.GreaterThan(ripperBase), "a head-on rush still kites the ring back");
            Assert.That(ahead, Is.EqualTo(18f * 0.95f).Within(1e-3f),
                "the kite stops inside the ripper's firing envelope");
            var trailing = Cost.CurledSquadRingRadius(in cfg, in rippers, ripperBase, -1f);
            Assert.That(trailing, Is.EqualTo(14.4f - 5.5f * (14.4f / 28f)).Within(1e-3f),
                "behind the rush the curl scales with the tightened ring");

            var rail = new ActuatorPack
            {
                primary = new ActuatorSpec { active = 1, maxRange = 50f },
                targetRadius = 1.5f,
            };
            Assert.That(Cost.CurledSquadRingRadius(in cfg, in rail, 28f, 1f), Is.EqualTo(33.5f).Within(1e-4f),
                "a ship already on the authored ring keeps the full curl");

            var ringOnly = cfg;
            ringOnly.wSquadSpread = 0f;
            ringOnly.wSquadRibbon = 0f;
            ringOnly.wSquadHerd = 0f;
            ringOnly.squadCommitWeight = 0f;
            ringOnly.wSquadOrbit = 0f;
            ringOnly.wSquadAlign = 0f;
            ringOnly.wSquadExpose = 0f;
            ringOnly.wSquadCover = 0f;
            ringOnly.wSquadCoverWounded = 0f;
            var rushed = Enemy(new float2(0f, 10f));
            rushed.actuators = rippers;
            Assert.That(Squad(At(0f, ahead), ringOnly, rushed), Is.EqualTo(0f).Within(1e-3f),
                "the engagement ring the cost sees is the curled one");
            Assert.That(Squad(At(0f, 19.9f), ringOnly, rushed), Is.GreaterThan(0.15f),
                "the old unclamped kite sits outside the curled ring");
        }

        [Test]
        public void Spread_RepelsAMateOnTheSameBearing()
        {
            var cfg = Cfg(spread: 2f, spreadWidth: 0.5f);
            var same = Squad(At(0f, 20f), cfg, plans: Plans(new float2(0f, 18f)));
            var opposite = Squad(At(0f, 20f), cfg, plans: Plans(new float2(0f, -18f)));
            Assert.That(same, Is.GreaterThan(1.5f));
            Assert.That(opposite, Is.LessThan(0.05f));
        }

        [Test]
        public void Ribbon_PullsOnlyTheTwoNearestMates()
        {
            var cfg = Cfg(ribbon: 2f, ribbonSpan: 16f);
            var close = Squad(At(0f, 0f), cfg, plans: Plans(new float2(10f, 0f)));
            var far = Squad(At(0f, 0f), cfg, plans: Plans(new float2(30f, 0f), new float2(40f, 0f)));
            var ignored = Squad(At(0f, 0f), cfg, plans: Plans(
                new float2(10f, 0f), new float2(12f, 0f), new float2(40f, 0f)));
            Assert.That(close, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(far, Is.GreaterThan(1f));
            Assert.That(ignored, Is.EqualTo(0f).Within(1e-4f), "the third mate is outside the k=2 ribbon");
        }

        [Test]
        public void Orbit_PrefersTheTangentialSpeed_AndAlign_MatchesMateHeading()
        {
            var orbit = Cfg(orbit: 1f, orbitSpeed: 18f);
            var matched = Squad(At(0f, 20f, vel: new float2(-18f, 0f)), orbit);
            var stopped = Squad(At(0f, 20f), orbit);
            Assert.That(matched, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(stopped, Is.GreaterThan(0.9f));

            var align = Cfg(align: 2f);
            var withMate = Squad(At(0f, 0f, vel: new float2(0f, 10f)), align, plans: Heading(new float2(0f, 1f)), step: 1);
            var against = Squad(At(0f, 0f, vel: new float2(0f, 10f)), align, plans: Heading(new float2(0f, -1f)), step: 1);
            Assert.That(withMate, Is.LessThan(0.05f));
            Assert.That(against, Is.GreaterThan(1f));
        }

        [Test]
        public void Expose_CostsTheNose_AndCover_PrefersTheShelteredRim()
        {
            var expose = Cfg(expose: 2f, exposeWidth: 0.6f);
            var nose = Squad(At(0f, 16f), expose);
            var tail = Squad(At(0f, -16f), expose);
            Assert.That(nose, Is.GreaterThan(1.5f));
            Assert.That(tail, Is.LessThan(0.05f));

            var cover = Cfg(cover: 1f, coverRim: 5.5f);
            var rock = Rock(new float2(0f, 12f), 3f, isAsteroid: true);
            var sheltered = Squad(At(0f, 20.5f), cover, rocks: rock);
            var exposed = Squad(At(0f, 3.5f), cover, rocks: rock);
            Assert.That(sheltered, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(exposed, Is.GreaterThan(0.9f));

            var hostileOrKeepOut = Rock(new float2(0f, 12f), 3f, isAsteroid: false);
            var nonAsteroidCover = Squad(At(0f, 20.5f), cover, rocks: hostileOrKeepOut);
            Assert.That(nonAsteroidCover, Is.EqualTo(1f).Within(1e-4f),
                "ships and weapon keep-outs must never count as asteroid cover");

            var wounded = Cfg(cover: 1f, coverRim: 5.5f, coverWounded: 2f);
            var calm = Squad(At(0f, 3.5f), wounded, rocks: Rock(new float2(0f, 12f), 3f, isAsteroid: true), hurt: 0f);
            var hurt = Squad(At(0f, 3.5f), wounded, rocks: Rock(new float2(0f, 12f), 3f, isAsteroid: true), hurt: 1f);
            Assert.That(hurt, Is.GreaterThan(calm * 2f), "hurtFraction raises cover weight");
        }

        [Test]
        public void Herd_PullsAcrossTheEscape_AndCommit_PenalizesBearingDrift()
        {
            var herd = Cfg(herd: 2f);
            var enemy = Enemy(vel: new float2(0f, 10f));
            var ahead = Squad(At(0f, 20f), herd, enemy);
            var behind = Squad(At(0f, -20f), herd, enemy);
            Assert.That(ahead, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(behind, Is.GreaterThan(1.5f));

            var commit = Cfg(commit: 3f);
            var held = Squad(At(0f, 20f), commit, bearing: math.PI / 2f);
            var drifted = Squad(At(0f, 20f), commit, bearing: math.PI / 2f + 0.4f);
            Assert.That(held, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(drifted, Is.GreaterThan(0.4f));
        }

        [Test]
        public void AllZeroWeights_AddNothing()
        {
            var state = At(0f, 12f, vel: new float2(8f, 0f));
            var enemy = Enemy(vel: new float2(0f, 6f));
            var matePlans = Plans(new float2(4f, 8f), new float2(-6f, 10f));
            var rock = Rock(new float2(3f, 4f), 2f);
            var silent = Squad(state, default, enemy, matePlans, rock, hurt: 1f, bearing: 0.2f);
            Assert.That(silent, Is.EqualTo(0f));

            var input = InputFor(enemy, matePlans, rock, 1f, 0.2f);
            var bare = Cfg();
            var ctx = Cost.EvalContext.Create(state, input, bare, 0);
            var off = Cost.EvaluateBreakdown(state, default, default, input, bare);
            var on = Cost.EvaluateBreakdown(state, default, default, input, Cfg(ring: 4f, radius: 20f));
            Assert.That(off.squad, Is.EqualTo(0f));
            Assert.That(on.squad, Is.GreaterThan(0f));
            Assert.That(on.total - off.total, Is.EqualTo(on.squad - off.squad).Within(1e-3f));
            Assert.That(Cost.Squad(state, ctx, input, bare, 0), Is.EqualTo(0f));
        }

        [Test]
        public void SprintAim_RelaxesOffTheRing_AndHoldsOnRingAtCombatSpeed()
        {
            var settled = Navigator.SquadSprintAimWeight(1f, relax: 1f, ringRadius: 20f,
                selfPos: new Vector2(0f, 20f), enemyPos: Vector2.zero);
            var offRing = Navigator.SquadSprintAimWeight(1f, relax: 1f, ringRadius: 20f,
                selfPos: new Vector2(0f, 40f), enemyPos: Vector2.zero);
            var orbitingFast = Navigator.SquadSprintAimWeight(1f, relax: 0.75f, ringRadius: 20f,
                selfPos: new Vector2(0f, 20f), enemyPos: Vector2.zero);
            Assert.That(settled, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(offRing, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(orbitingFast, Is.EqualTo(1f).Within(1e-4f),
                "on the engagement ring the aim weight stays full");
        }

        [Test]
        public void SquadPlanScan_CopiesPredictedStates_AndFallsBackToTickZeroLinear()
        {
            var ally = new GameObject("SquadMate");
            var recorderGo = new GameObject("Recorder");
            try
            {
                var ship = ally.AddComponent<Ship>();
                var nav = ally.AddComponent<Navigator>();
                if (!ally.GetComponent<Scout>()) ally.AddComponent<Scout>();
                var flight = ally.AddComponent<AIFlight>();
                if (!flight.Navigator)
                    typeof(AIFlight).GetProperty(nameof(AIFlight.Navigator)).SetValue(flight, nav);
                var scout = ally.GetComponent<Scout>();
                if (!flight.Scout)
                    typeof(AIFlight).GetProperty(nameof(AIFlight.Scout)).SetValue(flight, scout);
                ship.AdoptFlight(flight);
                var pose = new Kinematics(new Vector2(4f, 2f), new Vector2(3f, -1f), 0f, 0f, 0f);
                var movement = ally.AddComponent<global::Ships.Movement.MovementController>();
                typeof(Ship).GetProperty(nameof(Ship.Movement)).SetValue(ship, movement);
                movement.Initialize(null, () => pose, null, null, new StatusEffects());

                nav = flight.Navigator ? flight.Navigator : nav;
                var settings = ScriptableObject.CreateInstance<MpcSettings>();
                nav.mpcSettings = settings;
                nav.Initialize(new StubStatus(pose), Dynamics.Default, scout, new SeedScope(3), 0f);

                var recorder = recorderGo.AddComponent<Scout>();
                recorder.RecordSquadMatePlan(ship);
                var linear = recorder.SquadPlanScan;
                Assert.AreEqual(1, linear.mateCount);
                Assert.IsNull(linear.mates[0].predictedStates);
                Assert.That(linear.mates[0].pos.x, Is.EqualTo(4f).Within(1e-4f));
                Assert.That(linear.mates[0].pos.y, Is.EqualTo(2f).Within(1e-4f));

                var stretchCfg = new Config { dt = 0.1f, horizon = 6, horizonStretch = 2f };
                var t0 = stretchCfg.StepDt(0);
                var t1 = t0 + stretchCfg.StepDt(1);
                var fallbackStep1 = new float2(4f + 3f * t1, 2f + -1f * t1);

                nav.mpc.Plan(new MpcInputs
                {
                    kinematics = pose,
                    dt = 0.02f,
                    enemyYaw = float.NaN,
                    obstacleScan = new ObstacleScan(Array.Empty<DetectedObstacle>(), 0),
                    squadPlans = linear,
                    enableObstacleAvoidance = false,
                });
                nav.mpc.Solver.CopySquadPlans(in linear, in stretchCfg);
                Assert.That(nav.mpc.Solver.SquadPlans[0].x, Is.EqualTo(4f + 3f * t0).Within(1e-4f),
                    "fallback step 0 sits at post-step time StepDt(0)");
                Assert.That(nav.mpc.Solver.SquadPlans[1].x, Is.EqualTo(fallbackStep1.x).Within(1e-4f),
                    "fallback step 1 advances along the solver's stretched StepDt grid");
                Assert.That(nav.mpc.Solver.SquadPlans[1].y, Is.EqualTo(fallbackStep1.y).Within(1e-4f));
                Assert.IsTrue(nav.mpc.HasPredictedStates);

                recorder.ResetState();
                recorder.RecordSquadMatePlan(ship);
                var copied = recorder.SquadPlanScan;
                var predicted = nav.mpc.PredictedStates;
                Assert.AreSame(predicted, copied.mates[0].predictedStates);
                nav.mpc.Solver.CopySquadPlans(in copied, in stretchCfg);
                Assert.That(nav.mpc.Solver.SquadPlans[0].x, Is.EqualTo(predicted[0].pos.x).Within(1e-4f));
                Assert.That(nav.mpc.Solver.SquadPlans[3].y, Is.EqualTo(predicted[3].pos.y).Within(1e-4f));
                Assert.That(math.distance(nav.mpc.Solver.SquadPlans[1], fallbackStep1), Is.GreaterThan(1e-3f),
                    "a solved plan is not the fallback kinematic line");
            }
            finally
            {
                if (ally) UnityEngine.Object.DestroyImmediate(ally);
                if (recorderGo) UnityEngine.Object.DestroyImmediate(recorderGo);
            }
        }

        private float Squad(State state, Config cfg, CostInput? enemy = null, NativeArray<float2> plans = default,
            NativeArray<ObstacleData> rocks = default, float hurt = 0f, float bearing = float.NaN, int step = 0)
        {
            var input = enemy ?? Enemy();
            input = InputFor(input, plans, rocks, hurt, bearing);
            var ctx = Cost.EvalContext.Create(state, input, cfg, step);
            return Cost.Squad(state, ctx, input, cfg, step);
        }

        private static CostInput InputFor(CostInput enemy, NativeArray<float2> plans, NativeArray<ObstacleData> rocks,
            float hurt, float bearing) => new()
        {
            enemyPos = enemy.enemyPos,
            enemyVel = enemy.enemyVel,
            enemyYaw = enemy.enemyYaw,
            enemyYawRate = enemy.enemyYawRate,
            squadPlans = plans,
            squadMateCount = plans.IsCreated ? CountMates(plans) : 0,
            squadPlanHorizon = plans.IsCreated ? Stride(plans) : 0,
            obstacles = rocks,
            obstacleCount = rocks.IsCreated ? rocks.Length : 0,
            coverAsteroids = rocks,
            coverAsteroidCount = rocks.IsCreated ? rocks.Length : 0,
            hurtFraction = hurt,
            initialBearingRad = bearing,
            actuators = enemy.actuators,
        };

        private NativeArray<float2> Plans(params float2[] mates)
        {
            const int stride = 4;
            Replace(ref plans, mates.Length * stride);
            for (var m = 0; m < mates.Length; m++)
                for (var j = 0; j < stride; j++)
                    plans[m * stride + j] = mates[m];
            return plans;
        }

        private NativeArray<float2> Heading(float2 direction)
        {
            const int stride = 4;
            Replace(ref plans, stride);
            var step = math.normalizesafe(direction);
            for (var j = 0; j < stride; j++)
                plans[j] = new float2(8f, 0f) + step * j;
            return plans;
        }

        private NativeArray<ObstacleData> Rock(float2 position, float radius, bool isAsteroid = true)
        {
            if (rocks.IsCreated) rocks.Dispose();
            rocks = new NativeArray<ObstacleData>(1, Allocator.Persistent);
            rocks[0] = new ObstacleData
            {
                position = position,
                radius = radius,
                isAsteroid = isAsteroid ? (byte)1 : (byte)0,
            };
            return rocks;
        }

        private static void Replace(ref NativeArray<float2> buffer, int length)
        {
            if (buffer.IsCreated) buffer.Dispose();
            buffer = new NativeArray<float2>(length, Allocator.Persistent);
        }

        private static int Stride(NativeArray<float2> buffer) => 4;

        private static int CountMates(NativeArray<float2> buffer) => buffer.Length / 4;

        private static State At(float x, float y, float2 vel = default) =>
            new() { pos = new float2(x, y), vel = vel };

        private static CostInput Enemy(float2 vel = default) => new()
        {
            enemyPos = float2.zero,
            enemyVel = vel,
            enemyYaw = 0f,
        };

        private static Config Cfg(float ring = 0f, float radius = 20f, float curl = 0f, float spread = 0f,
            float spreadWidth = 0.62f, float ribbon = 0f, float ribbonSpan = 16f, float herd = 0f,
            float commit = 0f, float orbit = 0f, float orbitSpeed = 18f, float align = 0f,
            float expose = 0f, float exposeWidth = 0.6f, float cover = 0f, float coverRim = 5.5f,
            float coverWounded = 0f) => new()
        {
            dt = 0.1f,
            horizon = 8,
            wSquadRing = ring,
            squadRingRadius = radius,
            squadForwardCurl = curl,
            wSquadSpread = spread,
            squadSpreadWidthRad = spreadWidth,
            wSquadRibbon = ribbon,
            squadRibbonMaxSpan = ribbonSpan,
            wSquadHerd = herd,
            squadCommitWeight = commit,
            wSquadOrbit = orbit,
            squadOrbitSpeed = orbitSpeed,
            wSquadAlign = align,
            wSquadExpose = expose,
            squadExposeWidthRad = exposeWidth,
            wSquadCover = cover,
            squadCoverRim = coverRim,
            wSquadCoverWounded = coverWounded,
        };

        private sealed class StubStatus : IShipStatus
        {
            public StubStatus(Kinematics kinematics) => Kinematics = kinematics;
            public Kinematics Kinematics { get; }
            public ShipId Id { get; } = new(1);
            public Transform Transform => null;
            public Dynamics Dynamics => Movement.Dynamics.Default;
            public float HealthPct => 1f;
            public float ShieldPct => 1f;
            public bool BoostAvailable => false;
            public float BoostCooldownRemaining => 0f;
            public float BoostCooldownPct => 0f;
            public float MaxSpeed => 10f;
            public float MaxYawRate => 90f;
            public System.Collections.Generic.IReadOnlyList<Combat.Targeting.ITrackingMissile> TrackingMissiles =>
                Array.Empty<Combat.Targeting.ITrackingMissile>();
        }
    }
}
#endif
