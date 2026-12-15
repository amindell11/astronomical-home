#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Game.Player;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    /// <summary>Player flight commands for the unified scheme: coast, space brake, yaw-rate bank, and manual strafe.</summary>
    [Category("Core")]
    public class PlayerFlightAssistPlayModeTests : PlayModeWorldFixture
    {
        private sealed class RecordingPilot : IThrusters
        {
            public readonly List<FlightInput> Steps = new();
            public FlightInput Last => Steps[Steps.Count - 1];
            public void Drive(in FlightInput cmd) => Steps.Add(cmd);
        }

        private const float Timeout = 3f;
        private const float StoppedSpeed = 0.05f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private GameObject flightGo;
        private PlayerFlight flight;
        private StubShipStatus status;
        private RecordingPilot pilot;
        private Ship ship;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            flight = Object.Instantiate(TestAssets.LoadPlayerPilot());
            flightGo = flight.gameObject;
            status = new StubShipStatus { transform = flightGo.transform };
            pilot = new RecordingPilot();
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0)));
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(flightGo);
            DestroyTestObject(ship);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ReleasedKeys_CoastWithoutAutoBraking()
        {
            foreach (var assist in new[] { true, false })
            {
                flight.SetAssist(assist);
                Drift(new Vector2(12f, 9f));
                yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot");

                var cmd = pilot.Last;
                Assert.AreEqual(0f, cmd.thrust, $"assist {assist}: released keys do not thrust");
                Assert.AreEqual(0f, cmd.strafe, $"assist {assist}: released keys do not strafe");
                Assert.AreEqual(0f, cmd.spaceBrakeForceScale, $"assist {assist}: released keys do not brake");
                Assert.AreEqual(0f, BankOf(cmd), 1e-4f, $"assist {assist}: released keys hold the wings level");
            }
        }

        [UnityTest]
        public IEnumerator HoldingS_EngagesSpaceBrakeWithoutReverseThrust()
        {
            input.Press(keyboard.sKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0 && pilot.Last.spaceBrakeForceScale > 0f, Timeout,
                "holding S reached the pilot");

            Assert.AreEqual(0f, pilot.Last.thrust, "S does not reverse the main engines");
            Assert.Greater(pilot.Last.spaceBrakeForceScale, 0f, "S engages the space brake");
            Assert.AreEqual(1.75f, pilot.Last.spaceBrakeForceScale, 1e-4f, "a full S press uses the handling multiplier");
            Assert.IsTrue(pilot.Last.fullLateralThrust);
        }

        [UnityTest]
        public IEnumerator HoldingW_WithCursorSteering_BanksIntoForwardTurn_AndLevelsPastNinetyDegrees()
        {
            flight.SetScreenToGamePlane(_ => new Vector3(0f, 30f, 0f));
            input.Press(keyboard.wKey);

            yield return DrivePose(new Vector2(0f, 16f), 90f);
            var intoLeft = BankOf(pilot.Last);
            Assert.Greater(intoLeft, 0.9f, "a positive yaw rate banks left into the turn");

            yield return DrivePose(new Vector2(0f, 16f), -90f);
            Assert.Less(BankOf(pilot.Last), -0.9f, "a negative yaw rate banks right into the turn");

            yield return DrivePose(new Vector2(0f, 1f), 90f);
            var slow = BankOf(pilot.Last);
            Assert.Greater(slow, 0f, "slow forward flight still banks into the turn");
            Assert.Less(slow, intoLeft * 0.5f, "the bank fades at low forward speed");

            yield return DrivePose(new Vector2(16f, 0.5f), 90f);
            var slip = BankOf(pilot.Last);
            Assert.GreaterOrEqual(slip, 0f, "a slipping turn still banks with the yaw");
            Assert.Less(slip, intoLeft * 0.5f, "the bank fades when velocity slips off the nose");

            yield return DrivePose(new Vector2(0f, -16f), 90f);
            Assert.AreEqual(0f, BankOf(pilot.Last), 1e-4f, "moving backward past ninety degrees levels the wings");
        }

        [UnityTest]
        public IEnumerator ManualStrafe_OwnsBankImmediately_AndKeepsFullLateralThrust()
        {
            flight.SetScreenToGamePlane(_ => new Vector3(0f, 30f, 0f));
            input.Press(keyboard.wKey);
            yield return DrivePose(new Vector2(0f, 16f), -90f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0 && pilot.Last.thrust == 1f, Timeout,
                "W turning right reached the pilot");
            Assert.Less(BankOf(pilot.Last), -0.5f, "test premise: turning right establishes a right yaw-rate bank");

            input.Press(keyboard.aKey);
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0 && pilot.Last.thrust == 1f && pilot.Last.strafe < 0f, Timeout,
                "W and A reached the pilot");
            Assert.AreEqual(-pilot.Last.strafe, BankOf(pilot.Last), 1e-4f, "W+A immediately overrides yaw bank with strafe bank");
            Assert.IsTrue(pilot.Last.fullLateralThrust, "W+A keeps full lateral thrust");

            input.Release(keyboard.wKey);
            yield return null;
            input.Release(keyboard.aKey);
            yield return null;
            input.Press(keyboard.sKey);
            yield return null;
            input.Press(keyboard.dKey);
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(
                () => pilot.Steps.Count > 0 && pilot.Last.strafe > 0f && pilot.Last.thrust == 0f && pilot.Last.spaceBrakeForceScale > 0f, Timeout,
                "S and D reached the pilot");
            Assert.AreEqual(-pilot.Last.strafe, BankOf(pilot.Last), 1e-4f, "S+D banks with the strafe");
            Assert.IsTrue(pilot.Last.fullLateralThrust, "S+D keeps full lateral thrust");
        }

        [UnityTest]
        public IEnumerator SpaceBrake_StopsMovingShipWithoutReversing_AndLightsAppliedForce()
        {
            ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            ship.Initialize(0, 0, Projectiles);
            yield return null;

            var velocity = new Vector2(15f, 20f);
            var direction = velocity.normalized;
            ship.Rigidbody.linearVelocity = GamePlane.PlaneDirToWorld(velocity);
            ship.Rigidbody.WakeUp();
            var brake = new FlightInput { spaceBrakeForceScale = 1.75f };
            ship.Movement.Drive(brake);
            yield return new WaitForFixedUpdate();

            var brakeForce = ship.Movement.dbgBrake;
            Assert.That(brakeForce.sqrMagnitude, Is.GreaterThan(0f), "the space brake applied a force");
            Assert.That(Vector2.Dot(brakeForce.normalized, direction), Is.LessThan(-0.99f),
                "the brake opposes the diagonal velocity");
            Assert.AreNotEqual(Vector2.zero, ship.Movement.Applied.Force, "braking lights the applied-force readout");

            var speed = GamePlane.WorldDirToPlane(ship.Rigidbody.linearVelocity).magnitude;
            Assert.Less(speed, velocity.magnitude, "one physics step loses speed");

            var steps = 0;
            while (speed > StoppedSpeed && steps < 400)
            {
                var along = Vector2.Dot(GamePlane.WorldDirToPlane(ship.Rigidbody.linearVelocity), direction);
                Assert.Greater(along, -StoppedSpeed, "the brake does not reverse the ship");
                ship.Movement.Drive(brake);
                yield return new WaitForFixedUpdate();
                speed = GamePlane.WorldDirToPlane(ship.Rigidbody.linearVelocity).magnitude;
                steps++;
            }

            Assert.Greater(steps, 1, "holding the brake runs across physics steps");
            Assert.Less(speed, StoppedSpeed, "holding the brake brings the ship to rest");
            var restAlong = Vector2.Dot(GamePlane.WorldDirToPlane(ship.Rigidbody.linearVelocity), direction);
            Assert.Greater(restAlong, -StoppedSpeed, "rest does not reverse the original direction");
        }

        private IEnumerator DrivePose(Vector2 velocity, float yawRate)
        {
            status.kinematics = new Kinematics(Vector2.zero, velocity, 0f, yawRate, 0f);
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot");
        }

        private void Drift(Vector2 velocity)
        {
            status.kinematics = new Kinematics(Vector2.zero, velocity, 0f, 0f, 0f);
            pilot.Steps.Clear();
        }

        private static float BankOf(FlightInput cmd) => cmd.bankInput ?? float.NaN;
    }
}
#endif
