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
            profile.carveGrip = 3.5f;
            profile.maxCarveAccel = 35f;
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
        public IEnumerator HoldingW_CarvesForwardSlipTowardNose_WithoutChangingSpeed()
        {
            const float speed = 40f;
            input.Press(keyboard.wKey);
            foreach (var slipDeg in new[] { 30f, -30f })
            {
                var velocity = Slipped(slipDeg, speed);
                Drift(velocity);
                yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

                var carve = pilot.Last.carveAcceleration;
                var dt = Time.fixedDeltaTime;
                var next = velocity + carve * dt;
                var forward = Vector2.up;

                Assert.That(carve.sqrMagnitude, Is.GreaterThan(0f), $"slip {slipDeg}° produces a carve");
                Assert.AreEqual(velocity.magnitude, next.magnitude, 1e-4f, $"slip {slipDeg}° keeps speed");
                Assert.That(Vector2.Angle(next, forward), Is.LessThan(Vector2.Angle(velocity, forward)),
                    $"slip {slipDeg}° bends velocity toward the nose");
                Assert.That(carve.magnitude, Is.LessThanOrEqualTo(profile.maxCarveAccel + 1e-3f));
                Assert.That(carve.magnitude, Is.EqualTo(profile.maxCarveAccel).Within(0.05f),
                    $"slip {slipDeg}° clamps to the carving acceleration cap");
                Assert.That(Mathf.Sign(velocity.x * next.y - velocity.y * next.x), Is.EqualTo(Mathf.Sign(slipDeg)));
            }
        }

        [UnityTest]
        public IEnumerator FlipAndBurn_DropsCarvingAndBank_PastNinetyDegrees()
        {
            AimAt(Vector2.up);
            input.Press(keyboard.wKey);
            foreach (var slipDeg in new[] { 95f, 170f })
            {
                Drift(Slipped(slipDeg, 12f), yawRate: 90f);
                yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

                Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration, $"slip {slipDeg}°");
                Assert.AreEqual(0f, pilot.Last.bankInput, $"slip {slipDeg}°");
            }
        }

        [UnityTest]
        public IEnumerator HoldingW_WithCursorSteering_BanksIntoForwardTurn()
        {
            AimAt(Vector2.up);
            input.Press(keyboard.wKey);

            Drift(new Vector2(0f, 10f), yawRate: 90f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.That(pilot.Last.bankInput, Is.EqualTo(1f).Within(1e-5f));

            Drift(new Vector2(0f, 10f), yawRate: -45f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.That(pilot.Last.bankInput, Is.EqualTo(-0.5f).Within(1e-5f));

            Drift(new Vector2(0f, 2f), yawRate: 90f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.That(pilot.Last.bankInput, Is.EqualTo(0.5f).Within(1e-5f));

            Drift(Slipped(60f, 10f), yawRate: 90f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.That(pilot.Last.bankInput, Is.EqualTo(0.5f).Within(1e-4f));

            Drift(Slipped(-60f, 10f), yawRate: -90f);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.That(pilot.Last.bankInput, Is.EqualTo(-0.5f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator ManualStrafe_DisablesCarvingAndOwnsBank_UntilAssistDelayPasses()
        {
            Drift(Slipped(25f, 20f));
            input.Press(keyboard.wKey);
            input.Press(keyboard.aKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(step => Held(step) && step.cmd.strafe == -1f),
                Timeout, "manual left strafe reached the pilot");

            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);
            Assert.AreEqual(1f, pilot.Last.bankInput);

            input.Release(keyboard.aKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Last.carveAcceleration.sqrMagnitude > 0f,
                Timeout + profile.delay, "carving resumed after releasing strafe");

            var lastManual = pilot.Steps.Last(step => step.cmd.bankInput == 1f).at;
            foreach (var (at, cmd) in pilot.Steps.Where(step => step.at > lastManual))
            {
                if (at - lastManual < profile.delay)
                    Assert.AreEqual(Vector2.zero, cmd.carveAcceleration, $"carve {at - lastManual:F2}s after A was released");
                else
                    Assert.That(cmd.carveAcceleration.sqrMagnitude, Is.GreaterThan(0f),
                        $"carve {at - lastManual:F2}s after A was released");
            }
        }

        [UnityTest]
        public IEnumerator ZeroCarveSetting_DisablesCarving_WhileKeepingDriftBraking([Values(true, false)] bool zeroGrip)
        {
            if (zeroGrip) profile.carveGrip = 0f;
            else profile.maxCarveAccel = 0f;

            Drift(new Vector2(FastDrift, FastDrift));
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f);
            Assert.AreEqual(1f, pilot.Last.thrust);
        }

        [UnityTest]
        public IEnumerator AfterV_ADriftingShipWithNoKeysHeld_GetsNoThrustStrafeOrCarve()
        {
            Drift(new Vector2(FastDrift, FastDrift));
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot");
            Assert.AreEqual(-profile.strength, pilot.Last.thrust, 1e-6f, "test premise: the assist starts on and brakes");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);

            input.Press(keyboard.vKey);
            yield return null;
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout, "the flight drove the pilot after V");

            Assert.AreEqual(0f, pilot.Last.thrust, "no assist on thrust");
            Assert.AreEqual(0f, pilot.Last.strafe, "no assist on strafe");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);

            AimAt(Vector2.up);
            Drift(Slipped(20f, FastDrift), yawRate: 90f);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);
            Assert.That(pilot.Last.bankInput, Is.GreaterThan(0f), "forward-turn banking still tracks yaw with assist off");

            input.Press(keyboard.dKey);
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(step => step.cmd.strafe == 1f),
                Timeout, "manual right strafe reached the pilot");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);
            Assert.AreEqual(-1f, pilot.Last.bankInput);
        }

        [UnityTest]
        public IEnumerator CarveAcceleration_AppliesMassScaledForce_WithoutEnteringAppliedThrust()
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            try
            {
                ship.Initialize(0, 0, Projectiles);
                yield return null;

                var carve = new Vector2(12f, -5f);
                ship.Movement.Drive(new FlightInput { carveAcceleration = carve });
                yield return new WaitForFixedUpdate();

                var expected = carve * ship.Stats.mass;
                Assert.AreEqual(expected.x, ship.Movement.dbgCarve.x, 1e-3f);
                Assert.AreEqual(expected.y, ship.Movement.dbgCarve.y, 1e-3f);
                Assert.AreEqual(Vector2.zero, ship.Movement.Applied.Force);

                ship.Movement.Drive(default);
                yield return new WaitForFixedUpdate();

                var expectedVel = carve * Time.fixedDeltaTime;
                Assert.AreEqual(expectedVel.x, ship.Kinematics.vel.x, 0.02f);
                Assert.AreEqual(expectedVel.y, ship.Kinematics.vel.y, 0.02f);
            }
            finally
            {
                DestroyTestObject(ship);
            }
        }

        [UnityTest]
        public IEnumerator WhileWeaponPausesAssist_DisablesBrakingAndCarving()
        {
            var weapons = new PausingWeapons { AssistPaused = true };
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(0), weapons));
            Drift(new Vector2(FastDrift, FastDrift));
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout,
                "the flight drove the pilot while assist was paused");

            Assert.AreEqual(0f, pilot.Last.thrust, "paused assist does not brake thrust");
            Assert.AreEqual(0f, pilot.Last.strafe, "paused assist does not brake strafe");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);

            weapons.AssistPaused = false;
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Count > 0, Timeout,
                "the flight drove the pilot after assist resumed");

            Assert.AreEqual(-profile.strength, pilot.Last.thrust, 1e-6f, "assist brakes thrust again");
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f, "assist brakes strafe again");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration, "idle drift does not carve");

            weapons.AssistPaused = true;
            input.Press(keyboard.wKey);
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout, "holding W reached the pilot");

            Assert.AreEqual(1f, pilot.Last.thrust);
            Assert.AreEqual(0f, pilot.Last.strafe, "paused assist does not brake the drift");
            Assert.AreEqual(Vector2.zero, pilot.Last.carveAcceleration);

            weapons.AssistPaused = false;
            pilot.Steps.Clear();
            yield return AsyncAssert.WaitUntil(() => pilot.Steps.Any(Held), Timeout,
                "the flight drove the pilot after assist resumed while holding W");

            Assert.AreEqual(1f, pilot.Last.thrust);
            Assert.AreEqual(-profile.strength, pilot.Last.strafe, 1e-6f);
            Assert.That(pilot.Last.carveAcceleration.sqrMagnitude, Is.GreaterThan(0f));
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

        private static Vector2 Slipped(float slipDeg, float speed)
        {
            var rad = slipDeg * Mathf.Deg2Rad;
            return speed * new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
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
