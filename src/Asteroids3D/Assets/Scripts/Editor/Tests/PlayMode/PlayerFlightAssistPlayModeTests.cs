#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI.Scanning;
using Combat.Weapons;
using Game.Player;
using Movement;
using NUnit.Framework;
using Ships.Command;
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

namespace Tests.PlayMode
{
    [Category("Core")]
    public class PlayerFlightAssistPlayModeTests : PlayModeWorldFixture
    {
        private sealed class RecordingPilot : IThrusters
        {
            public readonly List<(float at, FlightInput cmd)> Steps = new();
            public FlightInput Last => Steps[Steps.Count - 1].cmd;
            public void Drive(in FlightInput cmd) => Steps.Add((Time.time, cmd));
        }

        private const string ProfilePath = "Assets/Settings/Game/FlightAssist.asset";
        private const float Timeout = 3f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private PlayerFlight flight;
        private StubShipStatus status;
        private RecordingPilot pilot;
        private FlightAssistProfile profile;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            profile = Object.Instantiate(TestAssets.Load<FlightAssistProfile>(ProfilePath));
            profile.delay = 0.2f;
            profile.fullLateralThrust = true;
            profile.lateralThrustMultiplier = 1f;
            profile.turnCoordination = 1f;
            flight = Object.Instantiate(TestAssets.LoadPlayerPilot());
            using var serialized = new SerializedObject(flight);
            serialized.FindProperty("assist").objectReferenceValue = profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            status = new StubShipStatus { transform = flight.transform };
            pilot = new RecordingPilot();
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0)));
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(flight);
            if (profile) Object.DestroyImmediate(profile);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ReleasingW_BrakesAForwardDrift_OnlyOnceTheDelayHasPassed()
        {
            Drift(new Vector2(0f, FastDrift));
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            input.Release(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(
                () => pilot.Steps[pilot.Steps.Count - 1].at - LastHeldAt() > profile.delay + Time.fixedDeltaTime,
                Timeout + profile.delay, "the flight drove the pilot past the delay");

            var heldAt = LastHeldAt();
            foreach (var (at, cmd) in pilot.Steps.Where(step => step.at > heldAt))
            {
                var expected = at - heldAt < profile.delay ? 0f : -profile.strength;
                Assert.AreEqual(expected, cmd.thrust, 1e-6f, $"thrust {at - heldAt:F2}s after W was released");
            }
        }

        [UnityTest]
        public IEnumerator HoldingW_BrakesSidewaysDriftWithoutBanking([Values(false, true)] bool aimWithCursor)
        {
            if (aimWithCursor) AimAt(Vector2.right);
            Drift(new Vector2(FastDrift, 0f));
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            Assert.AreEqual(1f, pilot.Last.thrust, "the held axis is exactly the input");
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f, "the released strafe axis brakes the sideways drift");
            Assert.AreEqual(0f, pilot.Last.bankInput);
        }

        [UnityTest]
        public IEnumerator HoldingW_CoordinatesTowardTheActualTurn()
        {
            const float forwardSpeed = 10f;
            input.Press(keyboard.wKey);
            foreach (var yawRate in new[] { -90f, 90f })
            {
                Drift(new Vector2(FastDrift, forwardSpeed), yawRate);
                yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

                Assert.That(pilot.Last.strafeAssistAcceleration * yawRate, Is.LessThan(0f));
                var expectedAcceleration = -Mathf.Sign(yawRate) * forwardSpeed * Mathf.PI / 2f * profile.turnCoordination;
                Assert.AreEqual(expectedAcceleration, pilot.Last.strafeAssistAcceleration, 1e-5f);
                Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f, "reactive drift braking still contributes");
            }
        }

        [UnityTest]
        public IEnumerator CursorSteering_ReducesLateralCorrectionsAndBankAsTheTurnWidens(
            [Values(45f, 90f, 120f)] float turnAngle)
        {
            const float yawRate = 45f;
            AimAt(Heading(-45f + turnAngle));
            Drift(new Vector2(FastDrift, FastDrift), yawRate);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            var expectedWeight = turnAngle switch { 45f => 1f, 90f => 0.352f, _ => 0f };
            Assert.AreEqual(1f, pilot.Last.lateralThrustMultiplier);
            Assert.AreEqual(-profile.strength * expectedWeight, pilot.Last.strafe, 1e-5f);
            var turnAcceleration = -FastDrift * (yawRate * Mathf.Deg2Rad) * profile.turnCoordination;
            Assert.AreEqual(turnAcceleration * expectedWeight, pilot.Last.strafeAssistAcceleration, 1e-5f);
            Assert.That(pilot.Last.bankInput, Is.EqualTo(0.5f * expectedWeight).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator AimingBehindTravel_KeepsTheFlipFreeAfterTheNoseReachesTheCursor()
        {
            const float cursorHeading = 170f;
            AimAt(Heading(cursorHeading));
            input.Press(keyboard.wKey);
            foreach (var (yaw, yawRate) in new[] { (30f, 90f), (90f, 90f), (cursorHeading, 0f) })
            {
                Drift(new Vector2(0f, FastDrift), yawRate, yaw);
                yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

                Assert.AreEqual(0f, pilot.Last.strafe, 1e-6f);
                Assert.AreEqual(0f, pilot.Last.strafeAssistAcceleration, 1e-6f);
                Assert.AreEqual(0f, pilot.Last.bankInput);
            }

            const float slowForwardSpeed = 0.1f;
            const float slowSidewaysSpeed = 0.01f;
            Drift(new Vector2(slowSidewaysSpeed, slowForwardSpeed), yawRate: 45f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "the pilot sampled the slow drift");

            var driftBraking = slowSidewaysSpeed / profile.fullBrakeSpeed * profile.strength;
            var turnAcceleration = slowForwardSpeed * (45f * Mathf.Deg2Rad) * profile.turnCoordination;
            Assert.That(-pilot.Last.strafe, Is.GreaterThan(driftBraking * 0.99f));
            Assert.That(-pilot.Last.strafeAssistAcceleration, Is.GreaterThan(turnAcceleration * 0.99f));
        }

        [UnityTest]
        public IEnumerator HeadingLock_KeepsLateralCorrectionWithTheCursorBehindTravel()
        {
            AimAt(Vector2.down);
            const float yawRate = 90f;
            Drift(new Vector2(FastDrift, FastDrift), yawRate);
            input.Press(keyboard.leftShiftKey);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(step => Held(step) && step.cmd.yawTorque == 0f),
                Timeout, "holding W with heading lock reached the pilot");

            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f);
            var turnAcceleration = -FastDrift * (yawRate * Mathf.Deg2Rad) * profile.turnCoordination;
            Assert.AreEqual(turnAcceleration, pilot.Last.strafeAssistAcceleration, 1e-5f);
            Assert.AreEqual(0f, pilot.Last.bankInput);
        }

        [UnityTest]
        public IEnumerator ManualStrafeOwnsTheBankUntilItsAssistDelayPasses()
        {
            AimAt(Vector2.up);
            Drift(new Vector2(0f, FastDrift), yawRate: -135f);
            input.Press(keyboard.wKey);
            input.Press(keyboard.aKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(step => Held(step) && step.cmd.strafe == -1f),
                Timeout, "manual left strafe reached the pilot");

            Assert.AreEqual(-1f, pilot.Last.strafe);
            Assert.AreEqual(0f, pilot.Last.strafeAssistAcceleration);
            Assert.AreEqual(1f, pilot.Last.bankInput);

            input.Release(keyboard.aKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.strafeAssistAcceleration > 0f,
                Timeout + profile.delay, "coordination resumed after releasing strafe");

            var lastManual = pilot.Steps.Last(step => step.cmd.strafe == -1f).at;
            var firstCoordinated = pilot.Steps.First(step => step.cmd.strafeAssistAcceleration > 0f).at;
            Assert.That(firstCoordinated - lastManual, Is.GreaterThanOrEqualTo(profile.delay));
            Assert.AreEqual(-1f, pilot.Last.bankInput);
        }

        [UnityTest]
        public IEnumerator BothOptionsOff_RetainsTheReactiveStrafeCommand()
        {
            profile.fullLateralThrust = false;
            profile.turnCoordination = 0f;
            Drift(new Vector2(FastDrift, FastDrift), yawRate: 90f);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            Assert.AreEqual(0f, pilot.Last.lateralThrustMultiplier);
            Assert.AreEqual(0f, pilot.Last.strafeAssistAcceleration);
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f);
        }

        [UnityTest]
        public IEnumerator AfterV_ADriftingShipWithNoKeysHeld_GetsNoThrustOrStrafe()
        {
            profile.lateralThrustMultiplier = 3f;
            Drift(new Vector2(FastDrift, FastDrift));
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot");
            Assert.AreEqual(-profile.strength, pilot.Last.thrust, 1e-6f, "test premise: the assist starts on and brakes");

            input.Press(keyboard.vKey);
            yield return null;
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot after V");

            Assert.AreEqual(0f, pilot.Last.thrust, "no assist on thrust");
            Assert.AreEqual(0f, pilot.Last.strafe, "no assist on strafe");

            AimAt(Vector2.up);
            Drift(new Vector2(0f, FastDrift), yawRate: 90f);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.AreEqual(0f, pilot.Last.strafeAssistAcceleration, "V also disables turn coordination");
            Assert.AreEqual(0f, pilot.Last.bankInput);

            input.Press(keyboard.dKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(step => step.cmd.strafe == 1f),
                Timeout, "manual right strafe reached the pilot");
            Assert.AreEqual(3f, pilot.Last.lateralThrustMultiplier, "manual strafe keeps the multiplier with assist off");
            Assert.AreEqual(-1f, pilot.Last.bankInput);
        }

        [UnityTest]
        public IEnumerator FullManualStrafe_NormalizesAppliedThrustAgainstItsMaximum([Values(1f, 3f)] float multiplier)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            try
            {
                ship.Initialize(0, 0, Projectiles);
                yield return null;

                ship.Movement.Drive(new FlightInput { strafe = 1f, lateralThrustMultiplier = multiplier });
                yield return new WaitForFixedUpdate();

                Assert.AreEqual(ship.Stats.maxStrafeForce * multiplier, ship.Movement.dbgStrafe.x, 1e-3f);
                Assert.AreEqual(1f, ship.Movement.Applied.Force.x, 1e-3f);
            }
            finally
            {
                DestroyTestObject(ship);
            }
        }

        [UnityTest]
        public IEnumerator WhileWeaponPausesAssist_DriftingShipWithNoKeysHeld_GetsNoAssistBraking()
        {
            var weapons = new PausingWeapons { AssistPaused = true };
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0), weapons));
            Drift(new Vector2(FastDrift, FastDrift));
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout,
                "the flight drove the pilot while assist was paused");

            Assert.AreEqual(0f, pilot.Last.thrust, "paused assist does not brake thrust");
            Assert.AreEqual(0f, pilot.Last.strafe, "paused assist does not brake strafe");

            weapons.AssistPaused = false;
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout,
                "the flight drove the pilot after assist resumed");

            Assert.AreEqual(-profile.strength, pilot.Last.thrust, 1e-6f, "assist brakes thrust again");
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f, "assist brakes strafe again");
        }

        private sealed class PausingWeapons : IWeaponContext
        {
            public bool AssistPaused { get; set; }
            public IReadOnlyList<WeaponSlot> Slots => Array.Empty<WeaponSlot>();
            public float ProjectileSpeed(WeaponSlot slot) => 0f;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) => targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, Span<DetectedObstacle.PlaneCircle> circles) => 0;
            public Gunsight Sight(WeaponSlot slot) => null;
        }

        // Past fullBrakeSpeed, so a braking axis spends exactly the profile's strength.
        private float FastDrift => 2f * profile.fullBrakeSpeed;

        private void AimAt(Vector2 heading)
        {
            status.dynamics = TestAssets.LoadCrimsonPrefab().ResolveStats().Dynamics;
            flight.SetScreenToGamePlane(_ => GamePlane.PlaneDirToWorld(heading) * 200f);
        }

        private static Vector2 Heading(float yaw)
        {
            var radians = yaw * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
        }

        private void Drift(Vector2 velocity, float yawRate = 0f, float yaw = 0f)
        {
            status.kinematics = new Kinematics(Vector2.zero, velocity, yaw, yawRate, 0f);
            pilot.Steps.Clear();
        }

        private static bool Held((float at, FlightInput cmd) step) => step.cmd.thrust == 1f;

        private float LastHeldAt() => pilot.Steps.Last(Held).at;
    }
}
#endif
