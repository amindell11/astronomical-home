#if UNITY_EDITOR
using AI.Navigation.Aim;
using AI.Navigation.MPC;
using AI.Scanning;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Pins the unified hybrid control-tape ActuatorSpec MPC:
    /// cover peek-shoot-tuck, a Veil clear-shot charge at step 0, engines kept on behind cover, Stealth cloak ambush & reveal,
    /// IonMine closed-loop pursuit lure, magazine last-round firing, TurboLaser cooldown hold, and
    /// RamDash moving-target identity exemption & mid-brake replan continuity.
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

            var looselyTracked = new CostInput { actuators = new ActuatorPack { fireConfidence = 0.4f } };
            Assert.That(Actuators.EvaluateHitProbability(in scatter, new float2(0f, -8f), 0f,
                    float2.zero, float2.zero, 1.5f, in looselyTracked, 0, 0f, out _),
                Is.LessThan(nearScatter), "a shot the gunner is unsure of is worth less");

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
        public void ChargeBehindPassingCover_StartsOnTheFirstClearStep()
        {
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            cfg.ApplyDynamics(in dyn);
            using var passing = new Unity.Collections.NativeArray<ObstacleData>(new[]
            {
                new ObstacleData { position = new float2(0f, -10f), velocity = new float2(8f, 0f), radius = 2f, isAsteroid = 1 },
            }, Unity.Collections.Allocator.Temp);
            var input = new CostInput
            {
                velocityReference = new float2(float.NaN, float.NaN),
                enemyYaw = math.PI,
                actuators = new ActuatorPack { primary = RailgunSpec(), targetRadius = 1.5f },
                obstacles = passing,
                obstacleCount = 1,
            };
            var rollout = new Rollout(new State { pos = new float2(0f, -20f) }, default,
                new CandidateAction { primaryFire = 1 }, in input, in cfg);

            var waited = 0;
            while (!Actuators.HasClearLos(rollout.state.pos, float2.zero, passing, 1, rollout.Time))
            {
                Assert.Less(waited, cfg.horizon - 1, "the rock clears the line inside the plan");
                var approach = new Control { thrust = 1f };
                rollout.Step(ref approach, waited, in input, in cfg, in dyn);
                Assert.AreEqual(1f, rollout.applied.thrust, $"step {waited}: the rock blocks the beam, so the engines stay on");
                waited++;
            }

            Assert.Greater(waited, 0, "the rock starts in the way");
            var fire = new Control { thrust = 1f };
            rollout.Step(ref fire, waited, in input, in cfg, in dyn);
            Assert.AreEqual(0f, rollout.applied.thrust, "the charge cuts the engines on the first clear step");
        }

        [Test]
        public void CloakedRailgunShip_WithAClearShot_StartsItsCharge()
        {
            // Only the shot scores here, so the plan waits only if the cloak forbids charging.
            settings.wSquadRing = 0f;
            settings.wSquadExpose = 0f;
            settings.wSquadCover = 0f;
            var pack = new ActuatorPack
            {
                primary = RailgunSpec(),
                keystone = StealthSpec(ready: false, activeNow: true),
                targetRadius = 1.5f,
            };
            var inputs = MakeInputs(new Kinematics(new Vector2(0f, -28f), Vector2.zero, 0f, 0f, 0f),
                Vector2.zero, Vector2.zero, math.PI, default, in pack);
            inputs.aimReference = new AimReference(0f, 0f);

            using var mpc = new Mpc(settings, DefaultShipDynamics(), 9u);
            Assert.AreEqual(1, mpc.Plan(in inputs).engagePrimary, "a cloaked sniper attacks out of its stealth");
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
        public void FiringFromStealth_EndsTheCloakAndItsSpeedOnThatStep()
        {
            var pack = new ActuatorPack
            {
                primary = ScattergunSpec(),
                keystone = StealthSpec(ready: false, activeNow: true),
                targetRadius = 1.5f,
            };
            var cfg = settings.ToConfig();
            var dyn = DefaultShipDynamics();
            var input = new CostInput { enemyYaw = math.PI, actuators = pack };
            // Close enough that the shot is worth the cloak.
            var state = new State { pos = new float2(0f, -6f), vel = new float2(0f, 19.5f) };

            (bool concealed, float speed) PlannedStep(byte fires)
            {
                var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
                var action = new CandidateAction { primaryFire = fires };
                var thrust = new Control { thrust = 1f };
                Actuators.StepTransition(ref rs, in action, in pack, in state, in thrust, in dyn,
                    in input, in cfg, 0, 0f, 0.1f, true, out var next, out _, out var stage);
                return (stage.concealed, math.length(next.vel));
            }

            var holding = PlannedStep(0);
            Assert.IsTrue(holding.concealed);
            Assert.That(holding.speed, Is.GreaterThan(dyn.maxSpeed + 0.05f), "holding fire, the plan keeps the cloak's speed");

            var firing = PlannedStep(1);
            Assert.IsFalse(firing.concealed, "the shot shows the ship");
            Assert.That(firing.speed, Is.LessThanOrEqualTo(dyn.maxSpeed + 0.05f),
                "weapons fire before the ship moves, so the shot's own step flies at the uncloaked cap");
        }

        [Test]
        public void AHeldTrigger_SpendsARoundPerCadence_AndScoresOnlyTheRoundsItHas()
        {
            var ripper = RipperSpec(ammo: 48);
            ripper.cadenceSeconds = 0.05f;
            var lastRound = RipperSpec(ammo: 1);
            lastRound.cadenceSeconds = 0.05f;

            Assert.AreEqual(5, HoldTrigger(ScattergunSpec(ammo: 6), 5, 0.1f, out _),
                "0.4 s into a 0.45 s cadence only the first shell is gone");
            Assert.AreEqual(44, HoldTrigger(ripper, 1, 0.2f, out var burstCost), "a 0.2 s step fires four 0.05 s rounds");
            Assert.AreEqual(0, HoldTrigger(lastRound, 1, 0.2f, out var lastRoundCost));
            Assert.That(burstCost, Is.LessThan(lastRoundCost), "one round left is worth less than a burst");

            int HoldTrigger(ActuatorSpec weapon, int steps, float stepDt, out float cost)
            {
                var pack = new ActuatorPack { primary = weapon, targetRadius = 1.5f };
                var rs = Actuators.InitRollout(in pack, float2.zero, float2.zero);
                var cfg = settings.ToConfig();
                var dyn = DefaultShipDynamics();
                var input = new CostInput { enemyYaw = math.PI, actuators = pack };
                var action = new CandidateAction { primaryFire = 1 };
                var state = new State { pos = new float2(0f, -8f) };
                cost = 0f;
                for (var step = 0; step < steps; step++)
                    cost += Actuators.StepTransition(ref rs, in action, in pack, in state, default, in dyn,
                        in input, in cfg, step, step * stepDt, stepDt, true, out _, out _, out _);
                return rs.primaryAmmo;
            }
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

        [TestCase(false)]
        [TestCase(true)]
        public void ProjectileAim_CoarseRolloutSettlesLikeTheLiveServo(bool coupled)
        {
            var dynamics = DefaultShipDynamics();
            var cfg = ProjectileAimConfig(coupled, stepDt: 0.2f, steps: 8);
            cfg.ApplyDynamics(in dynamics);
            var initial = new State { pos = new float2(0f, -9f), yaw = math.radians(-5f) };
            var reference = new AimReference(0f, 0f);
            var inputs = ProjectileAimInputs(in reference, float2.zero);
            using var buffers = new SolverBuffers(1u);
            var input = buffers.BuildCostInput(initial, in inputs);
            var rollout = new Rollout(initial, default, default, in input, in cfg);
            for (var step = 0; step < cfg.horizon; step++)
            {
                var control = default(Control);
                rollout.Step(ref control, step, in input, in cfg, in dynamics);
            }

            const float liveDt = 0.02f;
            var fine = initial;
            var liveSteps = (int)math.round(rollout.Time / liveDt);
            for (var step = 0; step < liveSteps; step++)
            {
                var pose = new Kinematics(fine.pos, fine.vel, math.degrees(fine.yaw), math.degrees(fine.yawRate), 0f);
                var torque = AimServo.YawTorque(in pose, in reference, in dynamics, settings);
                fine = Model.Step(fine, new Control { yawTorque = torque }, dynamics, liveDt);
            }

            Assert.That(math.degrees(rollout.state.yaw), Is.EqualTo(math.degrees(fine.yaw)).Within(1f));
            Assert.That(math.degrees(rollout.state.yawRate), Is.EqualTo(math.degrees(fine.yawRate)).Within(5f),
                "the coarse servo should have settled without swinging through the target");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProjectileAim_StrafingRolloutTracksAndScoresTheMovingLead(bool coupled)
        {
            var dynamics = DefaultShipDynamics();
            var cfg = ProjectileAimConfig(coupled, stepDt: 0.1f, steps: 16);
            cfg.ApplyDynamics(in dynamics);
            const float gunnerOffset = 0.25f;
            var initial = new State { pos = new float2(-3f, -9f) };
            var inputs = ProjectileAimInputs(AimReference.None, new float2(0f, 4f));

            float LeadAt(float2 shipPos, float time)
            {
                var toEnemy = inputs.enemyPos + inputs.enemyVel * time - shipPos;
                var lead = toEnemy + inputs.enemyVel * (math.length(toEnemy) / inputs.projectileSpeed);
                return math.atan2(-lead.x, lead.y) + gunnerOffset;
            }

            initial.yaw = LeadAt(initial.pos, 0f);
            inputs.aimReference = new AimReference(initial.yaw, 0.1f);
            using var buffers = new SolverBuffers(1u);
            var input = buffers.BuildCostInput(initial, in inputs);
            var rollout = new Rollout(initial, default, default, in input, in cfg);

            CostBreakdown terms = default;
            var before = initial;
            var stepTime = 0f;
            for (var step = 0; step < cfg.horizon; step++)
            {
                before = rollout.state;
                stepTime = rollout.Time;
                var strafe = new Control { strafe = 1f };
                terms = rollout.StepBreakdown(ref strafe, step, in input, in cfg, in dynamics);
            }

            var end = rollout.state;
            Assert.That(end.pos.x - initial.pos.x, Is.GreaterThan(8f), "the candidate moves laterally past the target");
            var leadError = math.abs(Cost.WrapRadians(end.yaw - LeadAt(end.pos, rollout.Time)));
            var toEnemy = inputs.enemyPos + inputs.enemyVel * rollout.Time - end.pos;
            var bearing = math.atan2(-toEnemy.x, toEnemy.y) + gunnerOffset;
            Assert.That(leadError, Is.LessThan(math.abs(Cost.WrapRadians(end.yaw - bearing))));
            Assert.That(leadError, Is.LessThan(math.radians(8f)),
                "the predicted nose stays near the candidate's lead with the gunner's initial offset");
            var facingCost = Cost.FacingCost(before.yaw, LeadAt(before.pos, stepTime), cfg.facingWidth) * cfg.wFacing;
            Assert.That(terms.facing, Is.EqualTo(facingCost).Within(1e-5f),
                "the facing cost measures error against the same moving lead");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AimForcedOffTheAnchor_HoldsItsOwnHeadingWhileTheShipStrafesPastTheEnemy(bool coupled)
        {
            var dynamics = DefaultShipDynamics();
            var cfg = ProjectileAimConfig(coupled, stepDt: 0.1f, steps: 16);
            cfg.ApplyDynamics(in dynamics);
            var initial = new State { pos = new float2(-3f, -9f) };
            var reference = new AimReference(0f, 0f, followsAnchor: false);
            var inputs = ProjectileAimInputs(in reference, float2.zero);
            using var buffers = new SolverBuffers(1u);
            var input = buffers.BuildCostInput(initial, in inputs);
            var rollout = new Rollout(initial, default, default, in input, in cfg);
            for (var step = 0; step < cfg.horizon; step++)
            {
                var strafe = new Control { strafe = 1f };
                rollout.Step(ref strafe, step, in input, in cfg, in dynamics);
            }

            Assert.That(math.abs(Cost.WrapRadians(rollout.state.yaw)), Is.LessThan(math.radians(8f)));
        }

        private Config ProjectileAimConfig(bool coupled, float stepDt, int steps)
        {
            settings.aimServoAccelFraction = 0.21f;
            settings.aimServoTau = 0.06f;
            settings.aimServoKp = 8f;
            var cfg = settings.ToConfig();
            cfg.dt = stepDt;
            cfg.horizon = steps;
            cfg.horizonStretch = 1f;
            if (!coupled) cfg.wActuatorPayoff = 0f;
            return cfg;
        }

        private static MpcInputs ProjectileAimInputs(in AimReference reference, float2 enemyVel)
        {
            var primary = LaserSpec(0f);
            primary.projectileSpeed = 12f;
            return new MpcInputs
            {
                enemyYaw = math.PI,
                enemyVel = enemyVel,
                projectileSpeed = primary.projectileSpeed,
                aimReference = reference,
                velocityReference = new float2(float.NaN, float.NaN),
                sentence = new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } },
                actuators = new ActuatorPack { primary = primary, targetRadius = 1.5f },
            };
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
