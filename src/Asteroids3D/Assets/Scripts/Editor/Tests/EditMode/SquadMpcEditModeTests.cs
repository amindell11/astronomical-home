#if UNITY_EDITOR
using AI;
using AI.Navigation.MPC;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Ships;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>The squad cost's terms, how a plan gives way to a mate's, and how far aim relaxes on the way to the ring.</summary>
    [Category("MPC")]
    public class SquadMpcEditModeTests
    {
        private NativeArray<float4> plans;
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
            var sealing = Cfg(radius: 28f, curl: 6f);
            Assert.That(Cost.CurledSquadRingRadius(in sealing, in layer, 4f, cosAhead: 1f), Is.EqualTo(4f).Within(1e-4f),
                "curl never pushes a ready layer out past its trigger radius");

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
        public void EveryFactionsCurledRing_StaysInsideItsReadyWeaponsRange()
        {
            var flown = 0;
            foreach (var guid in AssetDatabase.FindAssets($"t:{nameof(MpcSettings)}", new[] { "Assets/Settings/AI/MPC" }))
            {
                var settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (settings.wSquadRing <= 0f) continue;
                flown++;
                var cfg = settings.ToConfig();
                foreach (var range in new[] { 12f, 18f, 26f, 35f, 50f })
                {
                    var armed = new ActuatorPack
                    {
                        primary = new ActuatorSpec
                        {
                            active = 1,
                            maxRange = range,
                            resourceKind = ResourceKind.Magazine,
                            ammoCount = 1,
                        },
                        targetRadius = 1.5f,
                    };
                    var ring = Cost.EffectiveSquadRingRadius(in cfg, in armed);
                    foreach (var cosAhead in new[] { -1f, 0f, 1f })
                        Assert.That(Cost.CurledSquadRingRadius(in cfg, in armed, ring, cosAhead), Is.LessThan(range),
                            $"{settings.name}: range {range}, cosAhead {cosAhead}");
                }
            }
            Assert.That(flown, Is.GreaterThan(0), "some settings asset flies a squad ring");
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
        public void APlannedShip_GivesWayToItsMatesPlannedTurn_OrToItsDriftWhenItHasNoPlan()
        {
            Assert.That(PlannedSide(matePlan: null), Is.LessThan(0f), "the mate drifts right, so it goes left");

            var turningLeft = new State[16];
            for (var i = 0; i < turningLeft.Length; i++)
                turningLeft[i].pos = new float2(-2f * (i + 1), 18f);
            Assert.That(PlannedSide(turningLeft), Is.GreaterThan(0f), "the mate plans a left turn, so it goes right");
        }

        // Both ships start on one bearing from the enemy; only the spread term is armed.
        private static float PlannedSide(State[] matePlan)
        {
            var settings = ScriptableObject.CreateInstance<MpcSettings>();
            try
            {
                settings.wSquadSpread = 40f;
                var dynamics = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/Vanguard.prefab").ResolveStats().Dynamics;
                var mate = new SquadMatePlan(matePlan, new float2(0f, 18f), new float2(15f, 0f), new ShipId(1));
                var inputs = new MpcInputs
                {
                    kinematics = new Kinematics(new Vector2(0f, 20f), Vector2.zero, 0f, 0f, 0f),
                    velocityReference = new float2(float.NaN, float.NaN),
                    enemyYaw = 0f,
                    squadPlans = new SquadPlanScan(new[] { mate }, 1),
                };
                using var mpc = new Mpc(settings, dynamics, 7u);
                for (var i = 0; i < 10; i++)
                    mpc.Plan(in inputs);
                return mpc.PredictedStates[^1].pos.x;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        private float Squad(State state, Config cfg, CostInput? enemy = null, NativeArray<float4> plans = default,
            NativeArray<ObstacleData> rocks = default, float hurt = 0f, float bearing = float.NaN, int step = 0)
        {
            var input = enemy ?? Enemy();
            input = InputFor(input, plans, rocks, hurt, bearing);
            var ctx = Cost.EvalContext.Create(state, input, cfg, step);
            return Cost.Squad(state, ctx, input, cfg, step, 0f, Cost.StageEffects.None);
        }

        private static CostInput InputFor(CostInput enemy, NativeArray<float4> plans, NativeArray<ObstacleData> rocks,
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
        };

        private NativeArray<float4> Plans(params float2[] mates)
        {
            const int stride = 4;
            Replace(ref plans, mates.Length * stride);
            for (var m = 0; m < mates.Length; m++)
                for (var j = 0; j < stride; j++)
                    plans[m * stride + j] = new float4(mates[m], float2.zero);
            return plans;
        }

        private NativeArray<float4> Heading(float2 direction)
        {
            const int stride = 4;
            Replace(ref plans, stride);
            var step = math.normalizesafe(direction);
            for (var j = 0; j < stride; j++)
                plans[j] = new float4(new float2(8f, 0f) + step * j, float2.zero);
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

        private static void Replace(ref NativeArray<float4> buffer, int length)
        {
            if (buffer.IsCreated) buffer.Dispose();
            buffer = new NativeArray<float4>(length, Allocator.Persistent);
        }

        private static int Stride(NativeArray<float4> buffer) => 4;

        private static int CountMates(NativeArray<float4> buffer) => buffer.Length / 4;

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
    }
}
#endif
