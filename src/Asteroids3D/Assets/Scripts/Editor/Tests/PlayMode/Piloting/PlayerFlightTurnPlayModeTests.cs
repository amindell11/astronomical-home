#if UNITY_EDITOR
using System.Collections;
using Game.Player;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Ships.Movement;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Piloting
{
    [Category("Core")]
    public class PlayerFlightTurnPlayModeTests : PlayModeWorldFixture
    {
        private sealed class RecordingPilot : IThrusters
        {
            public int Steps { get; private set; }
            public FlightInput Last { get; private set; }

            public void Drive(in FlightInput cmd)
            {
                Last = cmd;
                Steps++;
            }
        }

        private const float Timeout = 3f;
        private const float DefaultTurnCarry = 0.95f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private PlayerFlight flight;
        private StubShipStatus status;
        private RecordingPilot pilot;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            flight = Object.Instantiate(TestAssets.LoadPlayerPilot());
            status = new StubShipStatus { transform = flight.transform };
            pilot = new RecordingPilot();
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0)));
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(flight);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator HoldingW_CarriesVelocityByMeasuredYaw_WeightedByForwardAlignment()
        {
            input.Press(keyboard.wKey);
            foreach (var (yawRate, alignment) in new[] { (90f, 1f), (-90f, 1f), (90f, 0.5f), (0f, 0.5f) })
            {
                Drift(new Vector2(Mathf.Sqrt(1f - alignment * alignment), alignment) * 12f, yawRate);
                var step = pilot.Steps;
                yield return AsyncAssert.WaitUntil(() => pilot.Steps > step && pilot.Last.thrust == 1f, Timeout,
                    "holding W reached the pilot");

                var angle = yawRate * Mathf.Deg2Rad * Time.fixedDeltaTime * DefaultTurnCarry * alignment;
                Assert.AreEqual(angle, pilot.Last.turnCarryRadians, 1e-6f);
                Assert.AreEqual(0f, pilot.Last.strafe);
            }
        }

        [UnityTest]
        public IEnumerator ZeroTurnCarry_DisablesCarryWhileHoldingW()
        {
            using var serialized = new SerializedObject(flight);
            serialized.FindProperty("turnCarry").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Drift(Vector2.up * 12f, 90f);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.thrust == 1f, Timeout, "holding W reached the pilot");

            Assert.AreEqual(0f, pilot.Last.turnCarryRadians);
        }

        [UnityTest]
        public IEnumerator ReleasingW_CoastsWithoutCarryOrBraking()
        {
            Drift(new Vector2(8f, 12f), 90f);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.thrust == 1f, Timeout, "holding W reached the pilot");
            Assert.Greater(pilot.Last.turnCarryRadians, 0f);

            input.Release(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.thrust == 0f, Timeout, "releasing W reached the pilot");
            var end = Time.fixedTime + 0.5f;
            do
            {
                Assert.AreEqual(0f, pilot.Last.thrust);
                Assert.AreEqual(0f, pilot.Last.strafe);
                Assert.AreEqual(0f, pilot.Last.turnCarryRadians);
                yield return new WaitForFixedUpdate();
            } while (Time.fixedTime < end);
        }

        [UnityTest]
        public IEnumerator FlipAndBurn_KeepsThrustAndDropsCarryAndBank()
        {
            AimAt(Vector2.up);
            input.Press(keyboard.wKey);
            foreach (var velocity in new[] { Vector2.right * 12f, new Vector2(8f, -12f), Vector2.down * 12f })
            {
                Drift(velocity, 90f);
                var step = pilot.Steps;
                yield return AsyncAssert.WaitUntil(() => pilot.Steps > step && pilot.Last.thrust == 1f, Timeout,
                    "holding W reached the pilot");

                Assert.AreEqual(0f, pilot.Last.turnCarryRadians);
                Assert.AreEqual(0f, pilot.Last.bankInput);
            }
        }

        [UnityTest]
        public IEnumerator HoldingW_WithCursorSteering_BanksWithTheForwardTurn()
        {
            AimAt(Vector2.up);
            input.Press(keyboard.wKey);
            foreach (var (velocity, yawRate, bank) in new[]
            {
                (new Vector2(0f, 10f), 90f, 1f),
                (new Vector2(0f, 10f), -45f, -0.5f),
                (new Vector2(0f, 2f), 90f, 0.5f),
                (new Vector2(Mathf.Sqrt(3f) * 5f, 5f), 90f, 0.5f)
            })
            {
                Drift(velocity, yawRate);
                var step = pilot.Steps;
                yield return AsyncAssert.WaitUntil(() => pilot.Steps > step && pilot.Last.thrust == 1f, Timeout,
                    "holding W reached the pilot");

                Assert.That(pilot.Last.bankInput, Is.EqualTo(bank).Within(1e-5f));
            }
        }

        [UnityTest]
        public IEnumerator ManualStrafe_UsesFullForceAtSpeedAndStacksWithCarry([Values(-1f, 1f)] float strafe)
        {
            var settings = TestAssets.LoadCrimsonPrefab().ResolveStats();
            Drift(Vector2.up * settings.maxSpeed, 90f);
            var key = strafe < 0f ? keyboard.aKey : keyboard.dKey;
            input.Press(key);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.strafe == strafe, Timeout, "manual strafe reached the pilot");

            Assert.AreEqual(0f, pilot.Last.turnCarryRadians);
            Assert.AreEqual(-strafe, pilot.Last.bankInput);
            Assert.AreEqual(strafe * settings.maxStrafeForce, Forces.ComputeOutputs(status.Kinematics, pilot.Last, settings).strafe.x, 1e-3f);

            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.thrust == 1f, Timeout, "holding W reached the pilot");

            Assert.AreEqual(strafe, pilot.Last.strafe);
            Assert.AreEqual(-strafe, pilot.Last.bankInput);
            Assert.AreEqual(90f * Mathf.Deg2Rad * Time.fixedDeltaTime * DefaultTurnCarry, pilot.Last.turnCarryRadians, 1e-6f);
            Assert.AreEqual(strafe * settings.maxStrafeForce, Forces.ComputeOutputs(status.Kinematics, pilot.Last, settings).strafe.x, 1e-3f);

            input.Release(key);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.strafe == 0f, Timeout, "releasing strafe reached the pilot");
            Assert.Greater(pilot.Last.turnCarryRadians, 0f);
        }

        [UnityTest]
        public IEnumerator Carry_AppliesMassScaledForce_WithoutChangingSpeed([Values(0.5f, 1f)] float thrustScale)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            try
            {
                ship.Initialize(0, 0, Projectiles);
                yield return null;

                const float angle = 0.1f;
                var velocity = new Vector2(4f, 8f);
                ship.Body.linearDamping = 0f;
                ship.Body.linearVelocity = GamePlane.PlaneDirToWorld(velocity);
                ship.Status.ApplyThrustDrag(thrustScale, 1f);
                ship.Movement.Drive(new FlightInput { turnCarryRadians = angle });
                yield return new WaitForFixedUpdate();

                var next = GamePlane.WorldDirToPlane(ship.Body.linearVelocity);
                Assert.AreEqual(velocity.magnitude, next.magnitude, 1e-4f);
                Assert.AreEqual(angle * thrustScale * Mathf.Rad2Deg, Vector2.SignedAngle(velocity, next), 1e-3f);
                var expectedForce = (next - velocity) * (ship.Body.mass / Time.fixedDeltaTime);
                Assert.That(Vector2.Distance(expectedForce, ship.Movement.dbgCarry), Is.LessThan(0.1f));
                Assert.AreEqual(Vector2.zero, ship.Movement.Applied.Force);

                ship.Body.linearDamping = ship.Stats.linearDrag;
                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();

                var coast = GamePlane.WorldDirToPlane(ship.Body.linearVelocity);
                var damped = next * (1f - ship.Stats.linearDrag * Time.fixedDeltaTime);
                Assert.That(Vector2.Distance(damped, coast), Is.LessThan(1e-3f));
            }
            finally
            {
                DestroyTestObject(ship);
            }
        }

        private void AimAt(Vector2 heading)
        {
            status.dynamics = TestAssets.LoadCrimsonPrefab().ResolveStats().Dynamics;
            flight.SetScreenToGamePlane(_ => GamePlane.PlaneDirToWorld(heading) * 200f);
        }

        private void Drift(Vector2 velocity, float yawRate)
        {
            status.kinematics = new Kinematics(Vector2.zero, velocity, 0f, yawRate, 0f);
        }
    }
}
#endif
