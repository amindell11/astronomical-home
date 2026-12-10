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
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Piloting
{
    [Category("Core")]
    public class PlayerFlightYawPlayModeTests : PlayModeWorldFixture
    {
        private const float SettleSeconds = 1.5f;
        private const float AimDistance = 200f;

        private sealed class RecordingPilot : IThrusters
        {
            public readonly List<FlightInput> Steps = new();
            public FlightInput Last => Steps[Steps.Count - 1];
            public void Drive(in FlightInput cmd) => Steps.Add(cmd);
        }

        private PlayModeInputTestFixture input;
        private GameObject flightGo;
        private Ship ship;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(flightGo);
            DestroyTestObject(ship);
            flightGo = null;
            ship = null;
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TwoDegreesOffTheNose_YawTorquePointsTowardTheCursor([Values(2f, -2f)] float offsetDeg)
        {
            var (flight, pilot) = SpawnStub(CrimsonDynamics(), yawDeg: 0f);
            flight.SetScreenToGamePlane(_ => AimPoint(offsetDeg));
            yield return null;
            pilot.Steps.Clear();
            yield return new WaitForFixedUpdate();

            Assert.That(pilot.Steps, Is.Not.Empty, "the flight drove a yaw command");
            if (offsetDeg > 0f)
                Assert.That(pilot.Last.yawTorque, Is.GreaterThan(0f), "a cursor 2° CCW of the nose torques CCW");
            else
                Assert.That(pilot.Last.yawTorque, Is.LessThan(0f), "a cursor 2° CW of the nose torques CW");
        }

        [UnityTest]
        public IEnumerator FixedAim_NoseSettlesWithinHalfADegree([Values(45f, 2f)] float offsetDeg)
        {
            ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            ship.Initialize(0, 0, Projectiles);
            ship.AddFlight(TestAssets.LoadPlayerPilot());
            var flight = (PlayerFlight)ship.Flight;
            var aim = AimPoint(offsetDeg);
            flight.SetScreenToGamePlane(_ => aim);

            yield return null;
            var steps = Mathf.CeilToInt(SettleSeconds / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();

            var body = ship.Rigidbody;
            var yaw = Vector3.SignedAngle(GamePlane.Forward, body.rotation * Vector3.up, GamePlane.Normal);
            var bearing = Vector3.SignedAngle(GamePlane.Forward,
                Vector3.ProjectOnPlane(aim - body.position, GamePlane.Normal), GamePlane.Normal);
            var yawRate = Vector3.Dot(body.angularVelocity, GamePlane.Normal) * Mathf.Rad2Deg;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, bearing)), Is.LessThan(0.5f),
                $"the nose is on a cursor {offsetDeg}° off the initial heading");
            Assert.That(Mathf.Abs(yawRate), Is.LessThan(5f), "and it is holding, not still swinging");
        }

        [UnityTest]
        public IEnumerator NoScreenProjector_YawTorqueStaysZero()
        {
            var (flight, pilot) = SpawnStub(default, yawDeg: 30f);
            Assert.That(flight.HasScreenProjectorConfigured, Is.False);
            yield return null;
            pilot.Steps.Clear();
            yield return new WaitForFixedUpdate();

            Assert.That(pilot.Steps, Is.Not.Empty, "the flight still drove the pilot");
            Assert.AreEqual(0f, pilot.Last.yawTorque);
        }

        [UnityTest]
        public IEnumerator StrafingPastOnNoseCursor_FeedforwardTorquesInBearingRotationDirection([Values(15f, -15f)] float lateralSpeed)
        {
            var (flight, pilot) = SpawnStub(CrimsonDynamics(), yawDeg: 0f, vel: new Vector2(lateralSpeed, 0f));
            flight.SetScreenToGamePlane(_ => GamePlane.PlaneDirToWorld(Vector2.up) * 20f);
            yield return null;
            pilot.Steps.Clear();
            yield return new WaitForFixedUpdate();

            Assert.That(pilot.Steps, Is.Not.Empty, "the flight drove a yaw command");
            if (lateralSpeed > 0f)
                Assert.That(pilot.Last.yawTorque, Is.GreaterThan(0f), "strafing right swings the bearing CCW, so the nose torques CCW");
            else
                Assert.That(pilot.Last.yawTorque, Is.LessThan(0f), "strafing left swings the bearing CW, so the nose torques CW");
        }

        [UnityTest]
        public IEnumerator CursorOnShipOrigin_ProducesFiniteBoundedYawTorque()
        {
            var (flight, pilot) = SpawnStub(CrimsonDynamics(), yawDeg: 15f, vel: new Vector2(20f, -10f));
            flight.SetScreenToGamePlane(_ => Vector3.zero);
            yield return null;
            pilot.Steps.Clear();
            yield return new WaitForFixedUpdate();

            Assert.That(pilot.Steps, Is.Not.Empty, "the flight drove a yaw command");
            Assert.That(float.IsFinite(pilot.Last.yawTorque), Is.True, "a cursor on the ship stays a finite yaw command");
            Assert.That(Mathf.Abs(pilot.Last.yawTorque), Is.LessThanOrEqualTo(1f), "and it stays inside the engine command range");
        }

        [UnityTest]
        public IEnumerator StrafingLiveShip_TracksFixedCursorWithinOneDegree()
        {
            ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            ship.Initialize(0, 0, Projectiles);
            ship.AddFlight(TestAssets.LoadPlayerPilot());
            var flight = (PlayerFlight)ship.Flight;
            flight.SetAssist(false);
            var aim = GamePlane.PlaneDirToWorld(Vector2.up) * 30f;
            flight.SetScreenToGamePlane(_ => aim);
            ship.Rigidbody.linearVelocity = GamePlane.PlaneDirToWorld(Vector2.right) * 12f;

            yield return null;
            var steps = Mathf.CeilToInt(0.6f / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();

            var body = ship.Rigidbody;
            var yaw = Vector3.SignedAngle(GamePlane.Forward, body.rotation * Vector3.up, GamePlane.Normal);
            var bearing = Vector3.SignedAngle(GamePlane.Forward,
                Vector3.ProjectOnPlane(aim - body.position, GamePlane.Normal), GamePlane.Normal);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, bearing)), Is.LessThan(1f),
                "a strafing ship keeps its nose on a fixed cursor");
        }

        [UnityTest]
        public IEnumerator StrafingWithFollowingCamera_StationaryCursorHoldsHeadingWithinHalfADegree()
        {
            ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            ship.Initialize(0, 0, Projectiles);
            ship.AddFlight(TestAssets.LoadPlayerPilot());
            var flight = (PlayerFlight)ship.Flight;
            flight.SetAssist(false);
            var cursorOffset = GamePlane.PlaneDirToWorld(Vector2.up) * 30f;
            flight.SetScreenToGamePlane(_ => ship.Rigidbody.position + cursorOffset);
            ship.Rigidbody.linearVelocity = GamePlane.PlaneDirToWorld(Vector2.right) * 12f;

            yield return null;
            var steps = Mathf.CeilToInt(0.6f / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();

            var body = ship.Rigidbody;
            var yaw = Vector3.SignedAngle(GamePlane.Forward, body.rotation * Vector3.up, GamePlane.Normal);
            var bearing = Vector3.SignedAngle(GamePlane.Forward,
                Vector3.ProjectOnPlane(cursorOffset, GamePlane.Normal), GamePlane.Normal);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, bearing)), Is.LessThan(0.5f),
                "a stationary screen cursor moving with a following camera does not pull the nose off heading");
        }

        private (PlayerFlight flight, RecordingPilot pilot) SpawnStub(Dynamics dynamics, float yawDeg, Vector2 vel = default)
        {
            var flight = Object.Instantiate(TestAssets.LoadPlayerPilot());
            flightGo = flight.gameObject;
            flightGo.transform.SetPositionAndRotation(Vector3.zero, GamePlane.Rotation);
            var status = new StubShipStatus
            {
                transform = flightGo.transform,
                dynamics = dynamics,
                kinematics = new Kinematics(Vector2.zero, vel, yawDeg, 0f, 0f),
            };
            var pilot = new RecordingPilot();
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0)));
            return (flight, pilot);
        }

        private static Dynamics CrimsonDynamics() => TestAssets.LoadCrimsonPrefab().ResolveStats().Dynamics;

        private static Vector3 AimPoint(float offsetDeg)
        {
            var heading = offsetDeg * Mathf.Deg2Rad;
            return GamePlane.PlaneDirToWorld(new Vector2(-Mathf.Sin(heading), Mathf.Cos(heading))) * AimDistance;
        }
    }
}
#endif
