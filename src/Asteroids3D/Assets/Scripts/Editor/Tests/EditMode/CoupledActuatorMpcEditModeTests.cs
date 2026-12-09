#if UNITY_EDITOR
using AI.Context;
using AI.Gunnery;
using AI.Navigation.MPC;
using AI.Scanning;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>
    /// Pins the unified hybrid control-tape ActuatorSpec MPC and smooth fire-control confidence:
    /// cover peek-shoot-tuck, Railgun CutsEngines drift-charging, a Veil clear-shot charge at step 0, engines kept on behind cover, Stealth cloak ambush & reveal,
    /// IonMine closed-loop pursuit lure, magazine last-round firing, TurboLaser cooldown hold,
    /// RamDash moving-target identity exemption & mid-brake replan continuity, and legacy invariance.
    /// </summary>
    [Category("MPC")]
    public class CoupledActuatorMpcEditModeTests
    {
        private MpcSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<MpcSettings>();
            settings.horizonSeconds = 1.7f;
            settings.rolloutDt = 0.1f;
            settings.horizonStretch = 2f;
            settings.samples = 128;
            settings.noiseStd = 0.55f;
            settings.noiseKnots = 5;
            settings.wFacing = 1f;
            settings.facingWidth = 1.5f;
            settings.wSquadRing = 1.8f;
            settings.squadRingRadius = 22f;
            settings.wSquadExpose = 2.8f;
            settings.squadExposeWidthRad = 0.65f;
            settings.wSquadCover = 2.2f;
            settings.squadCoverRim = 5.5f;
            settings.wActuatorPayoff = 2.8f;
            settings.actuatorShadowBase = 0.10f;
            settings.actuatorShadowScale = 0.70f;
        }

        [TearDown]
        public void TearDown()
        {
            if (settings) Object.DestroyImmediate(settings);
        }

        private static Dynamics DefaultShipDynamics() => new(
            mass: 100f,
            forwardAcc: 1800f,
            reverseAcc: 1200f,
            maxStrafeAcc: 1500f,
            minStrafeAcc: 900f,
            maxSpeed: 20f,
            maxYawRate: 4f,
            yawTorque: 2400f,
            angularDrag: 2f,
            linearDrag: 0.5f,
            yawInertia: 100f,
            shipRadius: 1.5f);

        private static ObstacleScan SingleAsteroid(Vector2 pos, float radius)
        {
            var buf = new[] { new DetectedObstacle(new Vector3(pos.x, pos.y, 0f), radius, null).AsAsteroid() };
            return new ObstacleScan(buf, 1);
        }

        private static ActuatorSpec LaserSpec(float stress, bool overheated = false, float cooldownRemaining = 0f) => new()
        {
            resourceKind = ResourceKind.Heat,
            active = 1,
            canTriggerNow = !overheated && cooldownRemaining <= 0f ? (byte)1 : (byte)0,
            needsLos = 1,
            breaksConcealment = 1,
            overheated = overheated ? (byte)1 : (byte)0,
            damage = 20f,
            projectileSpeed = 50f,
            maxRange = 30f,
            halfConeRad = 0.18f,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            resourceStress = stress,
            stressPerUse = 0.15f,
            recoveryPerSec = 0.30f,
            coolDownDelay = 0.4f,
            cooldownRemaining = cooldownRemaining,
            cadenceSeconds = 0.2f,
        };

        private static ActuatorSpec RipperSpec(int ammo, int maxAmmo = 48) => new()
        {
            resourceKind = ResourceKind.Magazine,
            active = 1,
            canTriggerNow = ammo > 0 ? (byte)1 : (byte)0,
            needsLos = 1,
            breaksConcealment = 1,
            damage = 6f,
            projectileSpeed = 60f,
            maxRange = 18f,
            halfConeRad = 6f * Mathf.Deg2Rad,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            resourceStress = ammo <= 0 ? 1f : 1f - ammo / (float)maxAmmo,
            stressPerUse = 1f / maxAmmo,
            recoveryPerSec = 0f,
            reloadTime = 1.5f,
            ammoCount = ammo,
            maxAmmo = maxAmmo,
            cadenceSeconds = 0.08f,
        };

        private static ActuatorSpec RailgunSpec() => new()
        {
            resourceKind = ResourceKind.None,
            active = 1,
            canTriggerNow = 1,
            needsLos = 1,
            breaksConcealment = 1,
            damage = 55f,
            projectileSpeed = 0f,
            maxRange = 45f,
            halfConeRad = 0.2f,
            breakAngleRad = 30f * Mathf.Deg2Rad,
            commitPoint = 2f / 3f,
            chargeTime = 0.7f,
            chargeThrustScale = 0f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            resourceStress = 0f,
            stressPerUse = 1f,
            recoveryPerSec = 0.4f,
            cadenceSeconds = 2.5f,
        };

        private static ActuatorSpec ScattergunSpec(int ammo = 6) => new()
        {
            resourceKind = ResourceKind.Magazine,
            active = 1,
            canTriggerNow = ammo > 0 ? (byte)1 : (byte)0,
            needsLos = 1,
            breaksConcealment = 1,
            damage = 64f,
            projectileSpeed = 42f,
            spreadRad = 22f * Mathf.Deg2Rad,
            maxRange = 22f,
            halfConeRad = 0.22f,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            resourceStress = ammo <= 0 ? 1f : 1f - ammo / 6f,
            stressPerUse = 1f / 6f,
            reloadTime = 1.8f,
            ammoCount = ammo,
            maxAmmo = 6,
            cadenceSeconds = 0.45f,
        };

        private static ActuatorSpec StealthSpec(bool ready = true, bool activeNow = false) => new()
        {
            active = 1,
            canTriggerNow = ready ? (byte)1 : (byte)0,
            isActiveNow = activeNow ? (byte)1 : (byte)0,
            activeTime = 2.5f,
            activeRemaining = activeNow ? 2.0f : 0f,
            chargeThrustScale = 1f,
            activeThrustScale = 1.45f,
            activeSpeedScale = 1.3f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 0f,
            resourceStress = ready ? 0f : 1f,
            stressPerUse = 1f,
            recoveryPerSec = 1f / 12f,
        };

        private static ActuatorSpec RamDashSpec(bool ready = true, bool brakingNow = false, float brakeLeft = 0f) => new()
        {
            active = 1,
            canTriggerNow = ready ? (byte)1 : (byte)0,
            isChargingNow = brakingNow ? (byte)1 : (byte)0,
            isActiveNow = 0,
            needsLos = 1,
            breaksConcealment = 1,
            seeksContact = 1,
            damage = 80f,
            maxRange = 22f,
            halfConeRad = 15f * Mathf.Deg2Rad,
            chargeTime = 0.4f,
            chargeRemaining = brakeLeft,
            activeTime = 0.45f,
            chargeThrustScale = 0f,
            activeThrustScale = 1f,
            activeSpeedScale = 1.5f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 0.25f,
            launchImpulse = 19500f,
            surgeAcceleration = 25f,
            resourceStress = ready ? 0f : 1f,
            stressPerUse = 1f,
            recoveryPerSec = 1f / 7f,
        };

        private static MpcInputs MakeInputs(Kinematics self, Vector2 enemyPos, Vector2 enemyVel, float enemyYaw,
            ObstacleScan scan, in ActuatorPack pack, ShipId enemyAnchorId = default)
        {
            var sentence = new IntentSentence
            {
                aim = new AimSlot { armed = true, weight = 1f },
            };
            return new MpcInputs
            {
                kinematics = self,
                dt = 0.04f,
                velocityReference = new float2(float.NaN, float.NaN),
                enemyPos = new float2(enemyPos.x, enemyPos.y),
                enemyVel = new float2(enemyVel.x, enemyVel.y),
                enemyYaw = enemyYaw,
                enemyDynamics = DefaultShipDynamics(),
                projectileSpeed = pack.primary.projectileSpeed,
                sentence = sentence,
                obstacleScan = scan,
                enableObstacleAvoidance = true,
                actuators = pack,
                enemyAnchorId = enemyAnchorId,
            };
        }

        [Test]
        public void ZeroActuatorWeight_LeavesSolverInLegacyMode()
        {
            settings.wActuatorPayoff = 0f;
            using var mpc = new Mpc(settings, DefaultShipDynamics(), 42u);
            var pack = new ActuatorPack { primary = LaserSpec(0f), targetRadius = 1.5f };
            var inputs = MakeInputs(new Kinematics(new Vector2(0f, -20f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, Vector2.zero, math.PI, default, in pack);

            var res = mpc.Plan(in inputs);
            Assert.AreEqual(0, res.actuatorControlled, "wActuatorPayoff == 0 must leave actuator control disabled");
        }

        [Test]
        public void DirectShotPhysics_PrefersCloseRangeForSpreadWeapon_AndZeroTofForHitscan()
        {
            var input = default(CostInput);

            var scatter = ScattergunSpec();
            var nearScatter = Actuators.EvaluateHitProbability(in scatter, new float2(0f, -8f), 0f,
                float2.zero, float2.zero, 1.5f, in input, 0, 0f, out var nearLos);
            var farScatter = Actuators.EvaluateHitProbability(in scatter, new float2(0f, -20f), 0f,
                float2.zero, float2.zero, 1.5f, in input, 0, 0f, out var farLos);

            Assert.IsTrue(nearLos && farLos);
            Assert.That(nearScatter, Is.GreaterThan(farScatter * 1.8f),
                "real angular pellet spread must make close-range scattergun shots much more valuable than distant ones");

            var rail = RailgunSpec();
            var farRail = Actuators.EvaluateHitProbability(in rail, new float2(0f, -35f), 0f,
                float2.zero, float2.zero, 1.5f, in input, 0, 0f, out var railLos);
            Assert.IsTrue(railLos);
            Assert.That(farRail, Is.GreaterThan(0.9f),
                "hitscan railgun (projectileSpeed == 0) must retain full hit probability at long range");
        }

        [Test]
        public void MagazineWeapon_AtOneRoundLeft_FiresLastRoundInsteadOfStallingForever()
        {
            settings.squadRingRadius = 28f;
            var pack = new ActuatorPack { primary = RipperSpec(ammo: 1, maxAmmo: 48), targetRadius = 1.5f };

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 612u);
            var inRange = MakeInputs(new Kinematics(new Vector2(0f, -14f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, Vector2.zero, math.PI, default, in pack);
            var res = mpc.Plan(in inRange);
            Assert.AreEqual(1, res.engagePrimary,
                "a 48-round magazine weapon at 1 round left must fire its last round to trigger reload instead of stalling forever");

            // Outside 18u on a 28u standoff ring: loaded primary breathes the ring inward toward 18u reach.
            var farInputs = MakeInputs(new Kinematics(new Vector2(0f, -26f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, Vector2.zero, math.PI, default, in pack);
            mpc.Plan(in farInputs);
            var endDist = math.length(mpc.PredictedStates[^1].pos);
            Assert.That(endDist, Is.LessThan(21f),
                $"loaded 18u magazine weapon on a 28u ring should close inside firing range (ended at {endDist:F2}u)");
        }

        [Test]
        public void TurboLaser_MidCooldownBetweenShots_HoldsTriggerForSpinUpAcrossPlanAndPlayback()
        {
            // Mid-cooldown between two rapid shots (0.08s remaining): trigger MUST stay held so spin-up never resets.
            var pack = new ActuatorPack { primary = LaserSpec(stress: 0.25f, overheated: false, cooldownRemaining: 0.08f), targetRadius = 1.5f };

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 613u);
            var inputs = MakeInputs(new Kinematics(new Vector2(0f, -15f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, Vector2.zero, math.PI, default, in pack);

            var planRes = mpc.Plan(in inputs);
            var playRes = mpc.Playback(in inputs);

            Assert.AreEqual(1, planRes.engagePrimary, "mid-cooldown between shots must keep trigger held so spin-up never drops");
            Assert.AreEqual(1, playRes.engagePrimary, "staggered playback tick must preserve trigger hold");
        }

        [Test]
        public void CoverPeekAndTuck_CoolShipPeeksPastRock_OverheatedShipStaysSheltered()
        {
            var rock = SingleAsteroid(new Vector2(0f, -12f), 4f);
            // Ship tucked right behind the rock rim at y = -20.5, enemy at origin looking south (yaw = PI).
            // Because wSquadExpose checks rock LOS occlusion, sitting behind the rock is truly sheltered!
            var self = new Kinematics(new Vector2(0f, -20.5f), Vector2.zero, 0f, 0f, 0f);

            using var coolMpc = new Mpc(settings, DefaultShipDynamics(), 101u);
            var coolPack = new ActuatorPack { primary = LaserSpec(0.05f), targetRadius = 1.5f };
            var coolInputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in coolPack);
            coolMpc.Plan(in coolInputs);
            var coolMaxLateral = MaxAbsX(coolMpc.PredictedStates);

            using var hotMpc = new Mpc(settings, DefaultShipDynamics(), 101u);
            var hotPack = new ActuatorPack { primary = LaserSpec(0.95f, overheated: true), targetRadius = 1.5f };
            var hotInputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in hotPack);
            hotMpc.Plan(in hotInputs);
            var hotMaxLateral = MaxAbsX(hotMpc.PredictedStates);

            Assert.That(coolMaxLateral, Is.GreaterThan(hotMaxLateral + 1.5f),
                $"cool ship should peek laterally past rock rim to fire ({coolMaxLateral:F2}u vs overheated {hotMaxLateral:F2}u)");
        }

        [Test]
        public void RailgunDriftPeek_BehindCover_PlansLateralDriftOutToFireInsteadOfChargingIntoRock()
        {
            var rock = SingleAsteroid(new Vector2(0f, -14f), 4.2f);
            var self = new Kinematics(new Vector2(0f, -23f), new Vector2(4f, 0f), 0f, 0f, 0f);
            var pack = new ActuatorPack { primary = RailgunSpec(), targetRadius = 1.5f };

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 77u);
            var inputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in pack);
            var res = mpc.Plan(in inputs);

            Assert.AreEqual(1, res.actuatorControlled);
            Assert.AreEqual(0, res.engagePrimary,
                "blocked behind a rock at step 0, a CutsEngines railgun must not prematurely charge into cover");
            Assert.That(MaxAbsX(mpc.PredictedStates), Is.GreaterThan(5.5f),
                "ship carrying a ready railgun behind cover should drift laterally past the rock rim for a clear beam");
        }

        [TestCase(75f, 1f, 1.7f)]
        [TestCase(50f, 1.3f, 2.2f)]
        [TestCase(60f, 1.3f, 2.2f)]
        public void VeilSettings_ClearRailgunShot_ChargesAtStepZero(float damage, float chargeTime, float cadenceSeconds)
        {
            const string veilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(veilPath);
            Assert.IsTrue(veil, veilPath);

            var rail = RailgunSpec();
            rail.damage = damage;
            rail.chargeTime = chargeTime;
            rail.cadenceSeconds = cadenceSeconds;
            rail.recoveryPerSec = 1f / cadenceSeconds;
            var pack = new ActuatorPack { primary = rail, targetRadius = 1.5f };
            var self = new Kinematics(new Vector2(0f, -veil.squadRingRadius), Vector2.zero, 0f, 0f, 0f);
            var inputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, default, in pack);
            // Aim servo holds the nose, so the charge is a hit whenever it starts.
            inputs.aimReference = new AimReference(0f, 0f);

            foreach (var seed in new uint[] { 1994u, 7u, 42u })
            {
                using var mpc = new Mpc(veil, DefaultShipDynamics(), seed);
                var res = mpc.Plan(in inputs);
                var step = mpc.Solver.LastWinningAction.primaryStep;
                Assert.AreEqual(1, res.actuatorControlled, $"seed {seed}");
                Assert.AreEqual(0, step, $"seed {seed} delayed the charge to primaryStep {step}");
                Assert.AreEqual(1, res.engagePrimary, $"seed {seed} left engagePrimary at 0 (primaryStep {step})");
            }
        }

        [Test]
        public void LiveRailgunCharge_BehindCover_KeepsTheTriggerForTheWeaponsOwnFirePlan()
        {
            var rock = SingleAsteroid(new Vector2(0f, -14f), 4.2f);
            var self = new Kinematics(new Vector2(0f, -23f), new Vector2(4f, 0f), 0f, 0f, 0f);
            var rail = RailgunSpec();
            rail.isChargingNow = 1;
            rail.isActiveNow = 1;
            rail.chargeProgress = 0.4f;
            rail.chargeRemaining = rail.chargeTime * 0.6f;
            var pack = new ActuatorPack { primary = rail, targetRadius = 1.5f };

            foreach (var seed in new uint[] { 77u, 7u, 42u })
            {
                using var mpc = new Mpc(settings, DefaultShipDynamics(), seed);
                var res = mpc.Plan(MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in pack));
                Assert.AreEqual(1, res.actuatorControlled, $"seed {seed}");
                Assert.AreEqual(1, res.engagePrimary,
                    $"seed {seed}: a live charge is not dropped by a solve that sees no shot at its end");
                Assert.AreEqual(1, mpc.Solver.LastWinningAction.primaryFire, $"seed {seed}");
                Assert.AreEqual(0, mpc.Solver.LastWinningAction.primaryStep, $"seed {seed}");
            }
        }

        [Test]
        public void VeilSettings_StoppedRailgunBehindCover_KeepsItsEnginesOn()
        {
            const string veilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(veilPath);
            Assert.IsTrue(veil, veilPath);

            var rock = SingleAsteroid(new Vector2(0f, -14.5f), 5f);
            var self = new Kinematics(new Vector2(0f, -29f), Vector2.zero, 0f, 0f, 0f);
            var rail = RailgunSpec();
            rail.damage = 75f;
            rail.chargeTime = 1f;
            rail.cadenceSeconds = 1.7f;
            rail.recoveryPerSec = 1f / 1.7f;
            var pack = new ActuatorPack { primary = rail, targetRadius = 1.5f, fireConfidence = 0.35f };
            var inputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in pack);

            foreach (var seed in new uint[] { 1994u, 7u, 42u })
            {
                using var mpc = new Mpc(veil, DefaultShipDynamics(), seed);
                var res = mpc.Plan(in inputs);
                Assert.AreEqual(1, res.actuatorControlled, $"seed {seed}");
                Assert.AreEqual(0, res.engagePrimary, $"seed {seed}: no charge starts into the rock");
                Assert.That(math.abs(res.thrust) + math.abs(res.strafe), Is.GreaterThan(0.2f),
                    $"seed {seed}: engines stay on behind cover (thrust {res.thrust:F2}, strafe {res.strafe:F2})");
            }
        }

        [TestCase(-1f)]
        [TestCase(1f)]
        public void RockEdgePeekPoint_IsTheNearestClearShotPastThatSidesEdge(float side)
        {
            var rock = new ObstacleData { position = new float2(0f, -14.5f), radius = 5f, isAsteroid = 1 };
            var self = new float2(0f, -29f);
            using var rocks = new Unity.Collections.NativeArray<ObstacleData>(new[] { rock }, Unity.Collections.Allocator.Temp);

            var peek = Actuators.RockEdgePeekPoint(self, float2.zero, in rock, side, 1.5f);

            Assert.IsTrue(Actuators.HasClearLos(peek, float2.zero, rocks, 1), $"the peek point {peek} sees past the rock");
            Assert.AreEqual(side, math.sign(peek.x), $"the peek point {peek} sits on the asked side");
            Assert.That(math.distance(peek, self), Is.LessThan(12f), $"the peek point {peek} hugs the rock's edge");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VeilSettings_StoppedRailgunBehindAWideRock_CloaksToPeekPastItsEdge(bool liveAim)
        {
            const string veilPath = "Assets/Settings/AI/MPC/MpcSettings_Veil.asset";
            var veil = AssetDatabase.LoadAssetAtPath<MpcSettings>(veilPath);
            Assert.IsTrue(veil, veilPath);

            var rock = SingleAsteroid(new Vector2(0f, -14.5f), 5f);
            var self = new Kinematics(new Vector2(0f, -29f), Vector2.zero, 0f, 0f, 0f);
            var rail = RailgunSpec();
            rail.damage = 50f;
            rail.beamRadius = 0.5f;
            rail.chargeTime = 1.3f;
            rail.cadenceSeconds = 2.2f;
            rail.recoveryPerSec = 1f / 2.2f;
            var pack = new ActuatorPack { primary = rail, keystone = StealthSpec(ready: true), targetRadius = 1.5f };
            var inputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, rock, in pack);
            if (liveAim) inputs.aimReference = new AimReference(0f, 0f);
            using var rocks = new Unity.Collections.NativeArray<ObstacleData>(new[]
            {
                new ObstacleData { position = new float2(0f, -14.5f), radius = 5f, isAsteroid = 1 },
            }, Unity.Collections.Allocator.Temp);

            foreach (var seed in new uint[] { 1994u, 7u, 42u })
            {
                using var mpc = new Mpc(veil, DefaultShipDynamics(), seed);
                var res = mpc.Plan(in inputs);
                Assert.AreEqual(1, res.actuatorControlled, $"seed {seed}");
                Assert.AreEqual(0, res.engagePrimary, $"seed {seed}: no charge starts into the rock");
                Assert.AreEqual(1, res.triggerKeystone, $"seed {seed}: the peek cloaks before it leaves cover");
                var clears = false;
                foreach (var state in mpc.PredictedStates)
                    clears |= Actuators.HasClearLos(state.pos, float2.zero, rocks, 1);
                Assert.IsTrue(clears, $"seed {seed}: the plan reaches past the rock's edge");
            }
        }

        [Test]
        public void ChargeBehindPassingCover_StartsOnTheFirstClearStep_AndPaysOnlyForAVoluntaryWait()
        {
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var pack = new ActuatorPack { primary = RailgunSpec(), targetRadius = 1.5f };
            var state = new State { pos = new float2(0f, -20f), vel = float2.zero, yaw = 0f };
            var strafe = new Control { strafe = 1f };
            // Clears the line between steps 2 and 3.
            using var passing = new Unity.Collections.NativeArray<ObstacleData>(new[]
            {
                new ObstacleData { position = new float2(0f, -10f), velocity = new float2(8f, 0f), radius = 2f, isAsteroid = 1 },
            }, Unity.Collections.Allocator.Temp);

            var covered = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack, obstacles = passing, obstacleCount = 1 };
            var coveredCost = RunToDischarge(new CandidateAction { primaryFire = 1, primaryStep = 0 }, in covered, out var coveredSeen, out var step0Strafe);
            Assert.AreEqual(1f, step0Strafe, 1e-5f, "behind cover the charge does not start, so the engines stay on");
            Assert.AreEqual(3, coveredSeen.startStep, "the charge starts on the first clear step");

            var open = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack };
            var waitedCost = RunToDischarge(new CandidateAction { primaryFire = 1, primaryStep = 3 }, in open, out var openSeen, out _);
            Assert.AreEqual(3, openSeen.startStep);
            Assert.AreEqual(coveredSeen.dischargeStep, openSeen.dischargeStep);

            var burstScale = cfg.wActuatorPayoff * (1f + 0.85f * math.max(0f, cfg.terminalMultiplier));
            Assert.AreEqual(burstScale * 0.55f * 3f, waitedCost - coveredCost, 1e-3f,
                "waiting 3 steps in the open pays the delay; waiting on the rock pays none");

            float RunToDischarge(CandidateAction action, in CostInput input, out (int startStep, int dischargeStep) seen, out float firstStrafe)
            {
                var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
                seen = (-1, -1);
                firstStrafe = float.NaN;
                for (var step = 0; step < 20; step++)
                {
                    var cost = Actuators.StepTransition(ref rs, in action, in pack, in state, in strafe, in dyn,
                        in input, in cfg, step, step * 0.1f, 0.1f, true, out _, out var applied, out _);
                    if (step == 0) firstStrafe = applied.strafe;
                    if (seen.startStep < 0 && rs.primaryCharging != 0) seen.startStep = step;
                    if (rs.pendingChargeFired != 0)
                    {
                        seen.dischargeStep = step;
                        return cost;
                    }
                }
                Assert.Fail("the charge never discharged");
                return 0f;
            }
        }

        [Test]
        public void ConcealedRailgunShip_MayStartACharge_AndChargesThroughItsStealthActivation()
        {
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var state = new State { pos = new float2(0f, -28f), vel = float2.zero, yaw = 0f };
            var input = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI };

            var cloaked = new ActuatorPack
            {
                primary = RailgunSpec(),
                keystone = StealthSpec(ready: false, activeNow: true),
                targetRadius = 1.5f,
            };
            var rng = new Unity.Mathematics.Random(9u);
            var proposal = Actuators.SampleCandidateAction(1, 17, default, in cloaked, false, true, false, false, false, false,
                ref rng);
            Assert.AreEqual(1, proposal.primaryFire, "concealed, the plain proposal still offers a railgun charge");

            var cloaking = new ActuatorPack
            {
                primary = RailgunSpec(),
                keystone = StealthSpec(ready: true, activeNow: false),
                targetRadius = 1.5f,
            };
            input.actuators = cloaking;
            var rs = Actuators.InitRollout(in cloaking, float2.zero, float2.zero);
            var action = new CandidateAction { primaryFire = 1, primaryStep = 0, keystoneFire = 1, keystoneStep = 0 };
            var noThrust = new Control();
            Actuators.StepTransition(ref rs, in action, in cloaking, in state, in noThrust, in dyn,
                in input, in cfg, 0, 0f, 0.1f, true, out _, out _, out _);
            Assert.AreEqual(1, rs.primaryCharging, "the charge starts on the step the ship cloaks");
            Assert.AreEqual(1, rs.step0PrimaryIntent);
        }

        [Test]
        public void CloakAmbush_ExposedScattergunShip_ActivatesStealthAndHoldsFireAtLongRange()
        {
            settings.wSquadCover = 0f;
            settings.wSquadExpose = 4.5f;
            settings.wSquadRing = 0.8f;
            var self = new Kinematics(new Vector2(0f, -21f), new Vector2(0f, 5f), 0f, 0f, 0f);
            var pack = new ActuatorPack
            {
                primary = ScattergunSpec(),
                keystone = StealthSpec(ready: true, activeNow: false),
                targetRadius = 1.5f,
            };

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 303u);
            var inputs = MakeInputs(self, Vector2.zero, Vector2.zero, math.PI, default, in pack);
            var res = mpc.Plan(in inputs);

            Assert.AreEqual(1, res.actuatorControlled);
            Assert.AreEqual(1, res.triggerKeystone,
                "exposed scattergun ship with ready Stealth should trigger Stealth to cross the nose cone unseen");
            Assert.AreEqual(0, res.engagePrimary,
                "scattergun ship must hold fire at 21u instead of breaking stealth for a weak wide-spread shot");
        }

        [Test]
        public void StealthReveal_FiringEndsConcealmentAndKeystoneBoostImmediately()
        {
            var pack = new ActuatorPack
            {
                primary = ScattergunSpec(),
                keystone = StealthSpec(ready: false, activeNow: true),
                targetRadius = 1.5f,
            };
            var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
            Assert.AreEqual(1, rs.concealed);
            Assert.That(rs.keystoneActive, Is.GreaterThan(1f));

            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var input = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack };
            var action = new CandidateAction { primaryFire = 1, primaryStep = 0 };
            // Point-blank 6u shot breaks stealth cleanly.
            var state = new State { pos = new float2(0f, -6f), vel = new float2(0f, 19.5f), yaw = 0f };
            var fullThrust = new Control { thrust = 1f };
            Actuators.StepTransition(ref rs, in action, in pack, in state, in fullThrust, in dyn,
                in input, in cfg, 0, 0f, 0.1f, true, out var revealedNext, out _, out _);

            Assert.AreEqual(0, rs.concealed, "firing a weapon with breaksConcealment must reveal immediately");
            Assert.AreEqual(0f, rs.keystoneActive, 1e-5f,
                "revealing from Stealth must immediately end Stealth speed/exposure protection");
            Assert.That(math.length(revealedNext.vel), Is.LessThanOrEqualTo(dyn.maxSpeed + 0.05f),
                "weapons execute before movement in live ticks, so the reveal step must integrate at uncloaked base maxSpeed");
        }

        [Test]
        public void SlowCadenceInstantFire_AdvancesPrimaryCooldownInsteadOfSpendingShotEveryStep()
        {
            var pack = new ActuatorPack { primary = ScattergunSpec(ammo: 6), targetRadius = 1.5f };
            var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var input = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack };
            var action = new CandidateAction { primaryFire = 1, primaryStep = 0 };
            var state = new State { pos = new float2(0f, -8f), vel = float2.zero, yaw = 0f };

            // Five 0.1s steps (0.4s elapsed) with 0.45s cadence must spend only 1 shell, not 5.
            for (var step = 0; step < 5; step++)
            {
                Actuators.StepTransition(ref rs, in action, in pack, in state, default, in dyn,
                    in input, in cfg, step, step * 0.1f, 0.1f, true, out _, out _, out _);
            }

            Assert.AreEqual(5, rs.primaryAmmo,
                "0.45s-cadence weapon across 0.4s of rollout steps must advance primaryCd and spend only 1 shell");
        }

        [Test]
        public void RamDash_AgainstMovingTargetInObstacleScan_TriggersWhenReachable_HoldsWhenOutOfReach_AndPreservesLaunchMidBrake()
        {
            settings.wSquadCover = 0f;
            settings.wSquadExpose = 0f;
            var enemyId = new ShipId(99);
            var pack = new ActuatorPack
            {
                primary = LaserSpec(0.3f),
                keystone = RamDashSpec(ready: true),
                targetRadius = 1.5f,
            };

            // 1. Reachable moving enemy (oblique approach at 10u): RamDash must trigger despite enemy sitting in ObstacleScan.
            var reachableVel = new Vector2(2f, -4f);
            var reachableScan = new ObstacleScan(new[] { new DetectedObstacle(Vector3.zero, 1.5f, null, reachableVel, shipId: enemyId) }, 1);
            using var mpc = new Mpc(settings, DefaultShipDynamics(), 717u);
            var self = new Kinematics(new Vector2(0f, -10f), new Vector2(0f, 6f), 0f, 0f, 0f);
            var reachableInputs = MakeInputs(self, Vector2.zero, reachableVel, math.PI, reachableScan, in pack, enemyId);
            var res = mpc.Plan(in reachableInputs);

            Assert.AreEqual(1, res.triggerKeystone,
                "RamDash against a reachable moving enemy flagged by ShipId in ObstacleScan must trigger via counterfactual physics");

            // 2. Unreachable fleeing enemy (12u away fleeing at +12 u/s -> 20.6u total gap > 13.5u dash reach): must HOLD cooldown.
            var fleeVel = new Vector2(0f, 12f);
            var fleeScan = new ObstacleScan(new[] { new DetectedObstacle(Vector3.zero, 1.5f, null, fleeVel, shipId: enemyId) }, 1);
            using var holdMpc = new Mpc(settings, DefaultShipDynamics(), 717u);
            var fleeInputs = MakeInputs(new Kinematics(new Vector2(0f, -12f), new Vector2(0f, 8f), 0f, 0f, 0f),
                Vector2.zero, fleeVel, math.PI, fleeScan, in pack, enemyId);
            var holdRes = holdMpc.Plan(in fleeInputs);

            Assert.AreEqual(0, holdRes.triggerKeystone,
                "RamDash must hold its cooldown when a fleeing enemy is physically beyond brake+dash reach");

            // 3. Replanning mid-brake must preserve the pending launch surge in PredictedStates.
            var midBrakePack = new ActuatorPack
            {
                primary = LaserSpec(0.3f),
                keystone = RamDashSpec(ready: false, brakingNow: true, brakeLeft: 0.2f),
                targetRadius = 1.5f,
            };
            var midInputs = MakeInputs(new Kinematics(new Vector2(0f, -10f), new Vector2(0f, 2f), 0f, 0f, 0f),
                Vector2.zero, reachableVel, math.PI, reachableScan, in midBrakePack, enemyId);
            mpc.Plan(in midInputs);
            var peakSpeed = 0f;
            for (var i = 0; i < mpc.PredictedStates.Length; i++)
                peakSpeed = math.max(peakSpeed, math.length(mpc.PredictedStates[i].vel));
            Assert.That(peakSpeed, Is.GreaterThan(22f),
                $"replanning mid-brake must preserve the pending launch above base 20 u/s cap (peak={peakSpeed:F2} u/s)");
        }

        [Test]
        public void MineLure_PursuingEnemyAndLiveMine_SteersBehindMineToPullEnemyIntoBlast()
        {
            settings.wSquadCover = 0f;
            settings.wSquadExpose = 0f;
            settings.wSquadRing = 0.4f;

            // Enemy at (0, 0) actively pursuing south at (0, -14). Armed live mine sits off-axis at (7.5, -16), trigger radius 4.5.
            var self = new Kinematics(new Vector2(0f, -24f), new Vector2(0f, -4f), 0f, 0f, 0f);
            var pack = new ActuatorPack
            {
                primary = LaserSpec(0.95f, overheated: true),
                targetRadius = 1.5f,
                hazardCount = 1,
                hazard0 = new TacticalHazard
                {
                    position = new float2(7.5f, -16f),
                    radius = 5f,
                    triggerRadius = 4.5f,
                    armingRemaining = 0f,
                    value = 70f,
                },
            };

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 505u);
            var inputs = MakeInputs(self, Vector2.zero, new Vector2(0f, -14f), math.PI, default, in pack);
            mpc.Plan(in inputs);

            var endPos = mpc.PredictedStates[^1].pos;
            Assert.That(endPos.x, Is.GreaterThan(3.5f),
                $"closed-loop pursuit prediction should pull the ship toward +x behind the live mine (ended at x={endPos.x:F2})");
        }

        [Test]
        public void SmoothFireControl_DecaysGraduallyOnBoostAndJink_InsteadOfHardResettingToZero()
        {
            var aim = ScriptableObject.CreateInstance<AimSettings>();
            try
            {
                aim.reactionDelay = 0f;
                aim.wanderSize = 0f;
                aim.startingError = 12f;
                aim.timeToTighten = 1f;
                aim.jinkThreshold = 5f;
                aim.resetOnBoost = true;
                aim.resetOnLostLineOfSight = false;

                var perception = new AimPerception(aim, new SeedScope(1));
                var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
                var id = new ShipId(9);
                const double dt = 1.0 / 64.0;
                for (var i = 0; i < 64; i++)
                {
                    var t = new EnemyTarget
                    {
                        id = id,
                        kinematics = new Kinematics(new Vector2(0f, 12f), Vector2.zero, 0f, 0f, 0f),
                    };
                    perception.Perceive(in self, in t, i * dt, 0f, out _, out _);
                }

                Assert.That(perception.FireConfidence, Is.GreaterThan(0.95f));

                var boosted = new EnemyTarget
                {
                    id = id,
                    kinematics = new Kinematics(new Vector2(0f, 12f), new Vector2(6f, 0f), 0f, 0f, 0f),
                    boostCooldownRemaining = 4f,
                };
                perception.Perceive(in self, in boosted, 64 * dt, 0f, out _, out _);
                Assert.That(perception.Earned.Progress, Is.GreaterThan(0.2f).And.LessThan(0.6f),
                    "a boost damps tracking instead of clearing it");
                Assert.That(perception.FireConfidence, Is.GreaterThan(0.45f).And.LessThan(0.8f));
            }
            finally
            {
                Object.DestroyImmediate(aim);
            }
        }

        [Test]
        public void RipperLastRound_ScoresSingleShotInsteadOfFullBatch()
        {
            var fastRipper = RipperSpec(ammo: 1, maxAmmo: 48);
            fastRipper.cadenceSeconds = 0.05f;
            var fullRipper = RipperSpec(ammo: 48, maxAmmo: 48);
            fullRipper.cadenceSeconds = 0.05f;

            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var action = new CandidateAction { primaryFire = 1, primaryStep = 0 };
            var state = new State { pos = new float2(0f, -10f), vel = float2.zero, yaw = 0f };

            var packOne = new ActuatorPack { primary = fastRipper, targetRadius = 1.5f };
            var rsOne = Actuators.InitRollout(in packOne, float2.zero, float2.zero);
            var inOne = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = packOne };
            var costOne = Actuators.StepTransition(ref rsOne, in action, in packOne, in state, default, in dyn,
                in inOne, in cfg, 0, 0f, 0.2f, true, out _, out _, out _);

            var packFull = new ActuatorPack { primary = fullRipper, targetRadius = 1.5f };
            var rsFull = Actuators.InitRollout(in packFull, float2.zero, float2.zero);
            var inFull = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = packFull };
            var costFull = Actuators.StepTransition(ref rsFull, in action, in packFull, in state, default, in dyn,
                in inFull, in cfg, 0, 0f, 0.2f, true, out _, out _, out _);

            Assert.AreEqual(0, rsOne.primaryAmmo);
            Assert.AreEqual(44, rsFull.primaryAmmo);
            Assert.That(costFull, Is.LessThan(costOne - 10f),
                $"4-shot batch must score much more payoff than 1 remaining round (full={costFull:F2}, one={costOne:F2})");
        }

        [Test]
        public void VentingLaser_HoldsFireUntilStressCoolsBelowVentTo()
        {
            var spec = LaserSpec(stress: 0.6f);
            spec.usesVenting = 1;
            spec.venting = 1;
            spec.ventTo = 0f;
            spec.coolDownDelay = 0f;
            spec.recoveryPerSec = 0.5f;

            var pack = new ActuatorPack { primary = spec, targetRadius = 1.5f };
            var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var input = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack };
            var action = new CandidateAction { primaryFire = 1, primaryStep = 0 };
            var state = new State { pos = new float2(0f, -12f), vel = float2.zero, yaw = 0f };

            // Step 0 while venting: must NOT fire or raise stress.
            Actuators.StepTransition(ref rs, in action, in pack, in state, default, in dyn,
                in input, in cfg, 0, 0f, 0.2f, true, out _, out _, out _);
            Assert.AreEqual(0, rs.step0PrimaryIntent, "venting laser must not authorize step-0 fire");
            Assert.AreEqual(1, rs.primaryVenting);
            Assert.That(rs.primaryStress, Is.LessThan(0.55f), "venting laser should cool instead of firing");
        }

        [Test]
        public void RamDashLastBrakeTick_LaunchesImmediatelyInsteadOfRestartingFullBrake()
        {
            var ram = RamDashSpec(ready: false, brakingNow: true, brakeLeft: 0f);
            ram.launchesNextStep = 1;
            var pack = new ActuatorPack { primary = LaserSpec(0.2f), keystone = ram, targetRadius = 1.5f };
            var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var input = new CostInput { enemyPos = float2.zero, enemyYaw = math.PI, actuators = pack };
            var state = new State { pos = new float2(0f, -10f), vel = float2.zero, yaw = 0f };

            Actuators.StepTransition(ref rs, default, in pack, in state, default, in dyn,
                in input, in cfg, 0, 0f, 0.1f, true, out var next, out _, out _);

            Assert.That(math.length(next.vel), Is.GreaterThan(dyn.maxSpeed + 2f),
                "RamDash on its last brake tick (launchesNextStep=1) must launch immediately on step 0");
        }

        [Test]
        public void ForcedKeystonePress_ConstrainsRolloutToTriggerAtStep0()
        {
            settings.wSquadCover = 0f;
            settings.wSquadExpose = 0f;
            var ram = RamDashSpec(ready: true);
            ram.forceTrigger = 1;
            var pack = new ActuatorPack { primary = LaserSpec(0.2f), keystone = ram, targetRadius = 1.5f };
            using var mpc = new Mpc(settings, DefaultShipDynamics(), 818u);
            var fleeInputs = MakeInputs(new Kinematics(new Vector2(0f, -15f), new Vector2(0f, 4f), 0f, 0f, 0f),
                Vector2.zero, new Vector2(0f, 14f), math.PI, default, in pack);

            var res = mpc.Plan(in fleeInputs);
            Assert.AreEqual(1, res.triggerKeystone, "forceTrigger=1 must constrain the coupled solver to honor a forced keystone press");
        }

        [Test]
        public void FireConfidence_ScalesRolloutHitProbability_AndTargetSwitchClearsReactionDelay()
        {
            var spec = LaserSpec(0.1f);
            var highInput = new CostInput { actuators = new ActuatorPack { fireConfidence = 1f } };
            var lowInput = new CostInput { actuators = new ActuatorPack { fireConfidence = 0.4f } };
            var pHigh = Actuators.EvaluateHitProbability(in spec, new float2(0f, -14f), 0f,
                float2.zero, float2.zero, 1.5f, in highInput, 0, 0f, out _);
            var pLow = Actuators.EvaluateHitProbability(in spec, new float2(0f, -14f), 0f,
                float2.zero, float2.zero, 1.5f, in lowInput, 0, 0f, out _);
            Assert.AreEqual(pHigh * 0.4f, pLow, 1e-4f, "fireConfidence must scale EvaluateHitProbability directly");

            var aim = ScriptableObject.CreateInstance<AimSettings>();
            try
            {
                aim.reactionDelay = 0.5f;
                aim.wanderSize = 0f;
                aim.startingError = 0f;
                var perception = new AimPerception(aim, new SeedScope(2));
                var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
                var shipA = new EnemyTarget { id = new ShipId(1), kinematics = new Kinematics(new Vector2(-20f, 0f), Vector2.zero, 0f, 0f, 0f) };
                var shipB = new EnemyTarget { id = new ShipId(2), kinematics = new Kinematics(new Vector2(20f, 0f), Vector2.zero, 0f, 0f, 0f) };

                perception.Perceive(in self, in shipA, 0.0, 0f, out _, out _);
                perception.Perceive(in self, in shipB, 0.1, 0f, out var posB, out _);
                Assert.That(posB.x, Is.GreaterThan(15f),
                    "switching target ShipId must clear stale reaction-delay history from the previous ship");
            }
            finally
            {
                Object.DestroyImmediate(aim);
            }
        }

        [Test]
        public void Breakdown_OfTheEmittedPlan_IsTheCostTheSolverScored()
        {
            settings.wSquadCover = 0f;
            using var mpc = new Mpc(settings, DefaultShipDynamics(), 31u);
            var pack = new ActuatorPack { primary = LaserSpec(0.2f), targetRadius = 1.5f };
            var inputs = MakeInputs(new Kinematics(new Vector2(0f, -14f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, new Vector2(2f, 0f), math.PI, default, in pack);
            inputs.hurtFraction = 0.5f;

            var res = mpc.Plan(in inputs);
            var breakdown = mpc.Solver.Breakdown(mpc.BestSequence, mpc.Solver.LastWinningAction, mpc.Solver.LastHorizon);

            Assert.AreEqual(1, res.actuatorControlled, "fixture must fly coupled");
            Assert.That(breakdown.actuatorPayoff, Is.LessThan(-0.05f * math.abs(res.cost)),
                "fixture must earn a payoff large enough that dropping it would show in the total");
            Assert.That(breakdown.total, Is.EqualTo(res.cost).Within(1e-3f * math.max(1f, math.abs(res.cost))),
                "the inspector breakdown must re-score the emitted plan as the solver scored it, payoff and actuator effects included");
        }

        [Test]
        public void AnchorWithNoArmedSlot_ReplaysThePlanThroughTheActuatorModel()
        {
            var dyn = DefaultShipDynamics();
            using var mpc = new Mpc(settings, dyn, 5u);
            var pack = new ActuatorPack { keystone = StealthSpec(ready: false, activeNow: true), targetRadius = 1.5f };
            var inputs = new MpcInputs
            {
                kinematics = new Kinematics(Vector2.zero, new Vector2(0f, 18f), 0f, 0f, 0f),
                dt = 0.04f,
                velocityReference = new float2(0f, 26f),
                enemyYaw = float.NaN,
                actuators = pack,
            };

            mpc.Plan(in inputs);
            var peakSpeed = 0f;
            foreach (var s in mpc.PredictedStates)
                peakSpeed = math.max(peakSpeed, math.length(s.vel));

            Assert.That(mpc.Solver.LastActuatorControlled, Is.True, "an armed kit with no enemy slot still solves coupled");
            Assert.That(peakSpeed, Is.GreaterThan(dyn.maxSpeed + 0.5f),
                "the published plan must replay the active Stealth's speed scale the solver planned with, not the base hull's cap");
        }

        private static float MaxAbsX(State[] states)
        {
            var best = 0f;
            for (var i = 0; i < states.Length; i++)
                best = math.max(best, math.abs(states[i].pos.x));
            return best;
        }
    }
}
#endif
