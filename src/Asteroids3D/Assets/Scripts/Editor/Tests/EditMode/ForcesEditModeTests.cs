using NUnit.Framework;
using Ships.Command;
using Ships.Loadout;
using Ships.Movement;
using Movement;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Physics")]
    public class ForcesEditModeTests
    {
        private ResolvedShipStats CreateTestSettings()
        {
            return new ResolvedShipStats
            {
                forwardForce = 1000f,
                reverseForce = 500f,
                maxStrafeForce = 800f,
                minStrafeForce = 400f,
                maxSpeed = 20f,
                yawTorque = 300f,
                maxBankAngle = 45f,
                bankTorque = 5000f,
            };
        }

        private static FlightInput CreateCommand(
            float thrust = 0f,
            float strafe = 0f,
            float boost = 0f,
            float yawTorque = 0f)
        {
            return new FlightInput
            {
                thrust = thrust,
                strafe = strafe,
                keystone = boost,
                yawTorque = yawTorque
            };
        }

        private static Kinematics CreateKinematics(Vector2 pos, Vector2 vel, float yawDeg)
        {
            return new Kinematics(pos, vel, yawDeg, 0f, 0f);
        }

        [Test]
        [Category("Smoke")]
        public void ComputeOutputs_ReturnsZero_WhenSettingsNotProvided()
        {
            var kin = CreateKinematics(Vector2.zero, Vector2.zero, 0f);
            var cmd = CreateCommand(thrust: 1f);

            var outs = Forces.ComputeOutputs(kin, cmd, null);
            Assert.AreEqual(Outputs.Zero.thrust, outs.thrust);
            Assert.AreEqual(Outputs.Zero.strafe, outs.strafe);
            Assert.AreEqual(Outputs.Zero.yawTorque, outs.yawTorque);
            Assert.AreEqual(Outputs.Zero.bank, outs.bank);
        }

        [Test]
        public void Strafe_FallsOffAgainstTheLiveCap()
        {
            var settings = CreateTestSettings();
            var atBaseCap = CreateKinematics(Vector2.zero, new Vector2(0f, settings.maxSpeed), 0f);
            var cmd = CreateCommand(strafe: 1f);

            var baseStrafe = Forces.ComputeOutputs(atBaseCap, cmd, settings).strafe.magnitude;
            var raisedStrafe = Forces.ComputeOutputs(atBaseCap, cmd, settings, speedScale: 1.5f).strafe.magnitude;

            Assert.AreEqual(settings.minStrafeForce, baseStrafe, 1e-3f, "at the cap, strafe is at its floor");
            Assert.Greater(raisedStrafe, baseStrafe, "with the cap raised, the same speed keeps more strafe authority");
        }

        [Test]
        public void ComputeOutputs_ComputesForces_FromCommandAndKinematics()
        {
            var settings = CreateTestSettings();
            var kin = CreateKinematics(Vector2.zero, Vector2.zero, 0f);
            var cmd = CreateCommand(thrust: 1f, strafe: 1f, yawTorque: 0.5f);

            var outs = Forces.ComputeOutputs(kin, cmd, settings);

            Assert.Greater(outs.thrust.magnitude, 0f);
            Assert.Greater(outs.strafe.magnitude, 0f);
            Assert.Greater(outs.yawTorque, 0f);
        }

        [Test]
        public void FullLateralThrust_KeepsMaxStrafeForceAtSpeed()
        {
            var settings = CreateTestSettings();
            var atCap = CreateKinematics(Vector2.zero, new Vector2(0f, settings.maxSpeed), 0f);
            var cmd = CreateCommand(strafe: 1f);
            cmd.fullLateralThrust = true;

            var strafe = Forces.ComputeOutputs(atCap, cmd, settings).strafe.magnitude;

            Assert.AreEqual(settings.maxStrafeForce, strafe, 1e-3f, "full lateral thrust stays at max strafe force at the cap");
        }

        [Test]
        public void BankOverride_SetsBankIndependentlyOfStrafe()
        {
            var settings = CreateTestSettings();
            var kin = CreateKinematics(Vector2.zero, Vector2.zero, 0f);
            var overridden = CreateCommand(strafe: 1f);
            overridden.bankInput = 0.5f;

            var bank = Forces.ComputeOutputs(kin, overridden, settings).bank;
            var coupled = Forces.ComputeOutputs(kin, CreateCommand(strafe: 1f), settings).bank;

            Assert.AreEqual(0.5f * settings.maxBankAngle, bank, 1e-3f, "an explicit bank ignores strafe");
            Assert.AreEqual(-settings.maxBankAngle, coupled, 1e-3f, "a null bank stays coupled to strafe, positive strafe banks right");
        }

        [Test]
        public void SpaceBrake_OpposesVelocityAndClampsToZeroStop()
        {
            var diagonal = new Vector2(3f, 4f);
            var limited = MovementController.ComputeSpaceBrakeForce(diagonal, 1f, 10f, 2f, 0.5f);
            Assert.AreEqual(-6f, limited.x, 1e-4f, "a diagonal brake opposes velocity on x");
            Assert.AreEqual(-8f, limited.y, 1e-4f, "a diagonal brake opposes velocity on y");

            var clamped = MovementController.ComputeSpaceBrakeForce(diagonal, 1f, 100f, 2f, 0.5f);
            Assert.AreEqual(-12f, clamped.x, 1e-4f, "the brake clamps to the force that stops in one step");
            Assert.AreEqual(-16f, clamped.y, 1e-4f, "the clamped brake stays opposite the diagonal");

            var slowDrift = MovementController.ComputeSpaceBrakeForce(new Vector2(5e-4f, 0f), 1f, 100f, 2f, 0.5f);
            Assert.AreEqual(-2e-3f, slowDrift.x, 1e-6f, "slow drift below 1e-3 still clamps to a one-step stop");

            var nearZero = MovementController.ComputeSpaceBrakeForce(new Vector2(1e-6f, 0f), 1f, 100f, 2f, 0.5f);
            Assert.AreEqual(Vector2.zero, nearZero, "speed at the near-zero threshold applies no brake");
            Assert.AreEqual(Vector2.zero, MovementController.ComputeSpaceBrakeForce(Vector2.zero, 1f, 100f, 2f, 0.5f),
                "zero velocity applies no brake");
        }
    }
}
