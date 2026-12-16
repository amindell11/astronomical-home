#if UNITY_EDITOR
using AI;
using AI.Context;
using AI.Navigation.Aim;
using AI.Navigation.MPC;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Pins the aim servo's law against the MPC's own yaw model, the yaw handover rule, and the Gunner's aim reference.</summary>
    [Category("AI")]
    public class AimServoEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Crimson.prefab";
        private const string MpcSettingsPath = "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset";
        private const float Dt = 0.02f;

        private MpcSettings settings;
        private Dynamics dynamics;
        private Config cfg;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(MpcSettingsPath);
            Assert.That(settings, Is.Not.Null, $"Missing MPC settings at {MpcSettingsPath}");
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");
            dynamics = ship.ResolveStats().Dynamics;
            cfg = settings.ToConfig();
            cfg.dt = Dt;
            cfg.ApplyDynamics(in dynamics);
        }

        private static Kinematics Pose(in State s) =>
            new(s.pos, s.vel, s.yaw * Mathf.Rad2Deg, s.yawRate * Mathf.Rad2Deg, 0f);

        private float Torque(float yawDeg, float yawRateDeg, float headingDeg, float rateDeg = 0f) =>
            AimServo.YawTorque(new Kinematics(Vector2.zero, Vector2.zero, yawDeg, yawRateDeg, 0f),
                new AimReference(headingDeg * Mathf.Deg2Rad, rateDeg * Mathf.Deg2Rad), in dynamics, settings);

        private State Step(State s, in AimReference reference)
        {
            var torque = AimServo.YawTorque(Pose(s), in reference, in dynamics, settings);
            return Model.Step(s, new Control { yawTorque = torque }, dynamics, cfg.dt);
        }

        private static float ErrorDeg(in State s, float headingRad) =>
            Mathf.Abs(Mathf.DeltaAngle(s.yaw * Mathf.Rad2Deg, headingRad * Mathf.Rad2Deg));

        [Test]
        public void Torque_TurnsTowardTheHeading_EitherSide_AndAcrossTheWrap()
        {
            Assert.Greater(Torque(0f, 0f, 30f), 0f, "a heading CCW of the nose torques CCW");
            Assert.Less(Torque(0f, 0f, -30f), 0f, "a heading CW of the nose torques CW");
            Assert.Greater(Torque(170f, 0f, -170f), 0f, "the short way from 170° to -170° is CCW through 180°");
            Assert.Less(Torque(-170f, 0f, 170f), 0f, "the short way from -170° to 170° is CW through 180°");
        }

        [Test]
        public void ClosedLoop_SettlesOnAFixedHeading_WithoutOvershoot()
        {
            var heading = 90f * Mathf.Deg2Rad;
            var reference = new AimReference(heading, 0f);
            var s = new State();
            var overshootDeg = 0f;
            for (var i = 0; i < 75; i++)
            {
                s = Step(s, in reference);
                overshootDeg = Mathf.Max(overshootDeg, (s.yaw - heading) * Mathf.Rad2Deg);
            }

            Assert.Less(ErrorDeg(s, heading), 1f, "1.5 s settles a 90° turn");
            Assert.Less(Mathf.Abs(s.yawRate * Mathf.Rad2Deg), 5f, "and holds it, not swinging through");
            Assert.Less(overshootDeg, 3f);
        }

        [Test]
        public void RateFeedforward_TracksARotatingHeading_WithNoStandingLag()
        {
            var rate = 60f * Mathf.Deg2Rad;
            var s = new State();
            for (var i = 0; i < 75; i++)
                s = Step(s, new AimReference(rate * i * Dt, rate));

            var heading = rate * 75 * Dt;
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(s.yaw * Mathf.Rad2Deg, heading * Mathf.Rad2Deg)), 1f,
                "the bearing rate is fed forward, so the nose rides the heading instead of trailing it");
        }

        [Test]
        public void Handover_TakesYawAtTheEngageWeight_AndReturnsItBelowTheReleaseWeight()
        {
            var handover = new YawHandover(settings);
            var live = new AimReference(0f, 0f);
            var between = (settings.aimServoEngageWeight + settings.aimServoReleaseWeight) / 2f;

            handover.UpdateAuthority(between);
            Assert.IsFalse(handover.ServoOwnsYaw(in live), "between the weights the MPC keeps the yaw it has");
            handover.UpdateAuthority(settings.aimServoEngageWeight);
            Assert.IsTrue(handover.ServoOwnsYaw(in live), "the engage weight takes yaw");
            handover.UpdateAuthority(between);
            Assert.IsTrue(handover.ServoOwnsYaw(in live), "between the weights the servo keeps the yaw it has");
            handover.UpdateAuthority(settings.aimServoReleaseWeight - 0.01f);
            Assert.IsFalse(handover.ServoOwnsYaw(in live), "below the release weight yaw returns");
            handover.UpdateAuthority(1f);
            Assert.IsFalse(handover.ServoOwnsYaw(AimReference.None), "no reference, no servo");
        }

        [Test]
        public void Handover_ObstacleThreatVetoesTheServo_UntilItHasStayedClearForTheHold()
        {
            var handover = new YawHandover(settings);
            var live = new AimReference(0f, 0f);
            handover.UpdateAuthority(1f);

            handover.ObserveThreat(true, Dt);
            Assert.IsFalse(handover.ServoOwnsYaw(in live), "the MPC keeps yaw while its obstacle handling fires");

            var clearSteps = Mathf.RoundToInt(settings.aimServoVetoHold / Dt);
            for (var i = 0; i < clearSteps / 2; i++) handover.ObserveThreat(false, Dt);
            Assert.IsFalse(handover.ServoOwnsYaw(in live), "and holds it partway through the veto hold");

            for (var i = 0; i < clearSteps; i++) handover.ObserveThreat(false, Dt);
            Assert.IsTrue(handover.ServoOwnsYaw(in live), "past the hold the servo takes yaw back");
        }

        [Test]
        public void AimReference_IsNone_WithoutATarget_AndFollowsTheInterceptBearing_WithOne()
        {
            var host = new GameObject("Gunner");
            try
            {
                var self = new Kinematics(new Vector2(1f, -2f), new Vector2(0f, 4f), 20f, 0f, 0f);
                var weapons = new StubWeaponContext();
                var gunner = host.AddComponent<Gunner>();
                gunner.Initialize(weapons, null, () => self, TestAimSettings.Perfect, new SeedScope(1),
                    ShipId.Invalid, new StubShipRegistry());
                Assert.IsFalse(gunner.PrimaryAimReference().live, "no target, no reference");

                var targetPos = new Vector2(12f, 9f);
                var targetVel = new Vector2(-3f, 2f);
                gunner.Aim(new EnemyTarget { kinematics = new Kinematics(targetPos, targetVel, 0f, 0f, 0f) });
                var reference = gunner.PrimaryAimReference();
                var toIntercept = TargetingMath.PredictIntercept(in self, targetPos, targetVel,
                    weapons.ProjectileSpeed(WeaponSlot.Primary)) - self.pos;

                Assert.IsTrue(reference.live);
                Assert.AreEqual(Mathf.Atan2(-toIntercept.x, toIntercept.y), reference.heading, 1e-5f,
                    "the heading is the bearing to the lead the Gunner fires with");

                gunner.HoldFire();
                Assert.IsFalse(gunner.PrimaryAimReference().live, "holding fire drops the reference");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AimReference_Rate_IsTheTimeDerivativeOfTheBearingToTheMovingIntercept()
        {
            var host = new GameObject("Gunner");
            try
            {
                var self = new Kinematics(new Vector2(1f, -2f), new Vector2(0f, 4f), 20f, 0f, 0f);
                var targetPos = new Vector2(12f, 9f);
                var targetVel = new Vector2(-3f, 2f);
                var weapons = new StubWeaponContext();
                var gunner = host.AddComponent<Gunner>();
                gunner.Initialize(weapons, null, () => self, TestAimSettings.Perfect, new SeedScope(1),
                    ShipId.Invalid, new StubShipRegistry());
                gunner.Aim(new EnemyTarget { kinematics = new Kinematics(targetPos, targetVel, 0f, 0f, 0f) });

                // Both ships coast and the shooter keeps its heading; the lead time still changes with range.
                float BearingAt(float time)
                {
                    var shooter = new Kinematics(self.pos + self.vel * time, self.vel, self.yaw, 0f, 0f);
                    var toAim = TargetingMath.AimPoint(in shooter, targetPos + targetVel * time, targetVel,
                        weapons.ProjectileSpeed(WeaponSlot.Primary)) - shooter.pos;
                    return Mathf.Atan2(-toAim.x, toAim.y);
                }

                const float h = 0.01f;
                Assert.AreEqual((BearingAt(h) - BearingAt(-h)) / (2f * h), gunner.PrimaryAimReference().rate, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
#endif
