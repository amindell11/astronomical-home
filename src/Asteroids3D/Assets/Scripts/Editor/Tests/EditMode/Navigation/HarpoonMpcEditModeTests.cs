#if UNITY_EDITOR
using AI.Navigation.MPC;
using Combat.Tethers;
using Movement;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Tests.EditMode.Navigation
{
    /// <summary>The solver's model of a harpoon's pull: a tether on the ship pulls its rollout by <see cref="TetherLaw"/>, and a fired yank lands after the hook's flight and delay, pulling both hulls together and cutting the hooked ship's engines.</summary>
    [Category("MPC")]
    public class HarpoonMpcEditModeTests
    {
        private const float Dt = 0.1f;
        private MpcSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<MpcSettings>();
            settings.horizonSeconds = 1.7f;
            settings.rolloutDt = Dt;
            settings.horizonStretch = 1f;
            settings.wActuatorPayoff = 2.8f;
            settings.actuatorShadowBase = 0.10f;
            settings.actuatorShadowScale = 0.70f;
        }

        [TearDown]
        public void TearDown()
        {
            if (settings) Object.DestroyImmediate(settings);
        }

        private static Dynamics Hull() => new(mass: 100f, forwardAcc: 1800f, reverseAcc: 1200f, maxStrafeAcc: 1500f,
            minStrafeAcc: 900f, maxSpeed: 40f, maxYawRate: 4f, yawTorque: 2400f, angularDrag: 2f, linearDrag: 0.5f,
            yawInertia: 100f, shipRadius: 1.5f);

        private static TetherPull Tethered(float length, float secondsLeft = 10f, float maxStretch = 0f) => new()
        {
            active = 1,
            farPos = new float2(0f, 20f),
            length = length,
            stiffness = 1000f,
            damping = 50f,
            reelRate = 5f,
            minLength = 2f,
            maxStretch = maxStretch,
            secondsLeft = secondsLeft,
        };

        [Test]
        public void TetheredRollout_PullsByTetherLaw_InBothRolloutPaths()
        {
            var dyn = Hull();
            var start = new State { vel = new float2(1f, -2f) };
            var tether = Tethered(10f);
            var reeled = TetherLaw.Reel(10f, tether.reelRate, tether.minLength, Dt);
            var separation = math.dot(-start.vel, new float2(0f, 1f));
            var tension = TetherLaw.Tension(20f, reeled, separation, tether.stiffness, tether.damping, tether.maxForce);
            Assert.That(tension, Is.GreaterThan(0f), "a taut tether pulls");
            var expected = Model.Step(start, default, dyn, Dt, new float2(0f, tension / dyn.mass));

            var uncoupled = settings.ToConfig();
            uncoupled.wActuatorPayoff = 0f;
            var coupled = settings.ToConfig();
            var armed = new ActuatorPack { primary = new ActuatorSpec { active = 1, chargeThrustScale = 1f } };
            foreach (var (cfg, pack, path) in new[] { (uncoupled, default(ActuatorPack), "servo"), (coupled, armed, "coupled") })
            {
                var input = new CostInput { enemyYaw = float.NaN, actuators = pack, tether = tether };
                Assert.AreEqual(path == "coupled", Rollout.Coupled(in cfg, in pack), path);
                var tethered = new Rollout(start, default, default, in input, in cfg);
                tethered.Advance(default, 0, in input, in cfg, in dyn);
                Assert.AreEqual(expected.vel.y, tethered.state.vel.y, 1e-4f, $"{path}: the pull is the live tension over the hull's mass");
                Assert.AreEqual(expected.pos.y, tethered.state.pos.y, 1e-4f, path);

                input.tether = default;
                var free = new Rollout(start, default, default, in input, in cfg);
                free.Advance(default, 0, in input, in cfg, in dyn);
                Assert.AreEqual(Model.Step(start, default, dyn, Dt).vel.y, free.state.vel.y, 1e-5f, $"{path}: no tether, no pull");
            }
        }

        [Test]
        public void TetherPull_Reels_AndDropsWhenItTimesOutOrSnaps()
        {
            var length = 10f;
            var pull = Tethered(10f).Accel(float2.zero, float2.zero, 0f, Dt, 100f, ref length);
            Assert.AreEqual(TetherLaw.Reel(10f, 5f, 2f, Dt), length, 1e-5f, "the rest length reels as it does live");
            Assert.That(pull.y, Is.GreaterThan(0f));

            length = 10f;
            Assert.AreEqual(float2.zero, Tethered(10f, secondsLeft: 0.05f).Accel(float2.zero, float2.zero, 0f, Dt, 100f, ref length));
            Assert.IsTrue(float.IsNaN(length), "a tether past its seconds drops");

            length = 10f;
            Assert.AreEqual(float2.zero, Tethered(10f, maxStretch: 4f).Accel(float2.zero, float2.zero, 0f, Dt, 100f, ref length));
            Assert.IsTrue(float.IsNaN(length), "a tether stretched past its limit snaps");
            Assert.AreEqual(float2.zero, Tethered(10f).Accel(float2.zero, float2.zero, Dt, Dt, 100f, ref length),
                "a dropped tether stays dropped");
        }

        private static ActuatorSpec Yank(int ammo = 3) => new()
        {
            resourceKind = ResourceKind.Magazine,
            active = 1,
            canTriggerNow = 1,
            needsLos = 1,
            projectileSpeed = 60f,
            maxRange = 30f,
            halfConeRad = 40f * Mathf.Deg2Rad,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            ventTo = -1f,
            stressPerUse = 1f / 3f,
            ammoCount = ammo,
            maxAmmo = 3,
            cadenceSeconds = 1f,
            yankImpulse = 1400f,
            yankDelay = 0.18f,
            yankEnginesOut = 0.45f,
        };

        [Test]
        public void YankShot_LandsAfterFlightAndDelay_PullsBothHulls_CutsEngines_AndPays()
        {
            var dyn = Hull();
            var cfg = settings.ToConfig();
            var pack = new ActuatorPack { secondary = Yank(), targetRadius = 1.5f, targetMass = 200f };
            var enemyPos = new float2(0f, 12f);
            var input = new CostInput { enemyPos = enemyPos, enemyYaw = 0f, actuators = pack };
            var self = new State();
            var fire = new CandidateAction { secondaryFire = 1, secondaryStep = 0 };

            var holdRs = Actuators.InitRollout(in pack, enemyPos, float2.zero);
            var holdCost = Actuators.StepTransition(ref holdRs, default, in pack, in self, default, in dyn, in input, in cfg,
                0, 0f, Dt, true, out _, out _, out _);
            var rs = Actuators.InitRollout(in pack, enemyPos, float2.zero);
            var fireCost = Actuators.StepTransition(ref rs, in fire, in pack, in self, default, in dyn, in input, in cfg,
                0, 0f, Dt, true, out var next, out _, out _);
            Assert.That(fireCost, Is.LessThan(holdCost), "a yank in reach pays for its engine cut");
            Assert.AreEqual(2, rs.secondaryAmmo);
            Assert.AreNotEqual(0, Actuators.PackStep0Mask(in rs, in pack) & CandidateAction.Step0SecondaryBit,
                "the solver commits the shot at step 0");

            var landsAt = 12f / 60f + 0.18f;
            var step = 1;
            for (; step * Dt < landsAt - 1e-3f; step++)
            {
                Assert.AreEqual(0f, math.length(next.vel), 1e-4f, "the hulls hold until the yank lands");
                Assert.AreEqual(0f, math.length(rs.pursuitVel), 1e-4f);
                Actuators.StepTransition(ref rs, in fire, in pack, in next, default, in dyn, in input, in cfg,
                    step, step * Dt, Dt, true, out next, out _, out _);
            }

            Assert.AreEqual(1400f / dyn.mass, next.vel.y, 0.05f, "the shooter takes its share of the yank");
            Assert.AreEqual(-1400f / pack.targetMass, rs.pursuitVel.y, 1e-3f, "the hooked ship takes its share");
            Assert.AreEqual(0.45f - Dt, rs.enemyEnginesOut, 1e-4f, "the hooked ship's engines stay cut");
            Assert.AreEqual(2, rs.secondaryAmmo, "the busy hook holds the next shot");
        }

        [Test]
        public void YankShot_OutOfReach_HoldsFire()
        {
            var dyn = Hull();
            var cfg = settings.ToConfig();
            var pack = new ActuatorPack { secondary = Yank(), targetRadius = 1.5f, targetMass = 200f };
            var enemyPos = new float2(0f, 45f);
            var input = new CostInput { enemyPos = enemyPos, enemyYaw = 0f, actuators = pack };
            var rs = Actuators.InitRollout(in pack, enemyPos, float2.zero);
            var fire = new CandidateAction { secondaryFire = 1, secondaryStep = 0 };
            Actuators.StepTransition(ref rs, in fire, in pack, default, default, in dyn, in input, in cfg,
                0, 0f, Dt, true, out _, out _, out _);
            Assert.AreEqual(3, rs.secondaryAmmo);
            Assert.AreEqual(0f, rs.yankIn);
        }
    }
}
#endif
