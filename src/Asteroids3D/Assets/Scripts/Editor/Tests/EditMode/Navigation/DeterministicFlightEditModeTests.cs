#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using AI.Formations;
using AI.Navigation.Flight;
using AI.Navigation.MPC;
using AI.Scanning;
using Game.Dev;
using Movement;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Navigation
{
    [Category("AI")]
    public class DeterministicFlightEditModeTests
    {
        private static readonly Dynamics BulwarkDynamics = new(
            mass: 215f, forwardAcc: 8100f, reverseAcc: 1800f, maxStrafeAcc: 4800f, minStrafeAcc: 3900f,
            maxSpeed: 21f, maxYawRate: 140f * Mathf.Deg2Rad, yawTorque: 18000f, angularDrag: 3f, linearDrag: 0.3f,
            yawInertia: 215f, shipRadius: 1.5f);

        private MpcSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<MpcSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            if (settings) UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public void ArrivalGuidance_TransitHysteresis_EntersFarAndExitsClose()
        {
            var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var inTransit = false;

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(25f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out var farVel, out var farFaceVel);
            Assert.IsTrue(inTransit, "25u error must enter Transit mode");
            Assert.IsTrue(farFaceVel, "Transit mode must point nose along travel velocity");
            Assert.Greater(farVel.x, 12f, "Far ship must sprint toward its slot");

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(7f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out _, out var midFaceVel);
            Assert.IsTrue(inTransit, "7u sits inside the hysteresis band, so Transit stays latched");
            Assert.IsTrue(midFaceVel);

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(3f, 0f), Vector2.zero,
                hasAimTarget: true, ref inTransit, out var closeVel, out var closeFaceVel);
            Assert.IsFalse(inTransit, "3u error must exit Transit back to StationKeep");
            Assert.IsFalse(closeFaceVel, "StationKeep must hold nose on the combat target");
            Assert.Greater(closeVel.x, 2f);
            Assert.Less(closeVel.x, 12f);
        }

        [Test]
        public void ArrivalGuidance_AtSlot_FeedsForwardTargetVelocity()
        {
            var self = new Kinematics(new Vector2(10f, 5f), Vector2.zero, 0f, 0f, 0f);
            var slotVel = new Vector2(-4f, 6f);
            var inTransit = false;

            ArrivalGuidance.Compute(in self, in BulwarkDynamics, new Vector2(10f, 5f), slotVel,
                hasAimTarget: true, ref inTransit, out var desiredVel, out _);

            Assert.AreEqual(slotVel.x, desiredVel.x, 1e-4f);
            Assert.AreEqual(slotVel.y, desiredVel.y, 1e-4f);
        }

        [Test]
        public void VelocityAvoidance_ClearSpace_ReturnsDesiredUntouched()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(30f, 0f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);
            var desired = new Vector2(0f, 12f);

            var safe = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding);

            Assert.IsFalse(avoiding);
            Assert.AreEqual(desired.x, safe.x, 1e-4f);
            Assert.AreEqual(desired.y, safe.y, 1e-4f);
        }

        [Test]
        public void VelocityAvoidance_HeadOnObstacle_DeflectsAndCommitsToOneSide()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(0f, 10f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);
            var desired = new Vector2(0f, 12f);

            var first = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding1);
            var second = avoidance.Resolve(in self, in BulwarkDynamics, desired, in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding2);

            Assert.IsTrue(avoiding1);
            Assert.IsTrue(avoiding2);
            Assert.Greater(Mathf.Abs(first.x), 2f, "Head-on rock must deflect laterally");
            Assert.AreEqual(Mathf.Sign(first.x), Mathf.Sign(second.x),
                "Side commitment hysteresis must keep the same dodge side");
        }

        [Test]
        public void VelocityAvoidance_PenetratingObstacle_SteersOutward()
        {
            var avoidance = new VelocityAvoidance();
            var self = new Kinematics(new Vector2(0f, 0f), Vector2.zero, 0f, 0f, 0f);
            var rock = new DetectedObstacle(new Vector3(0f, 2f, 0f), 3f, null);
            var scan = new ObstacleScan(new[] { rock }, 1);

            var safe = avoidance.Resolve(in self, in BulwarkDynamics, new Vector2(0f, 8f), in scan,
                enableAvoidance: true, multiSphere: true, safetyMargin: 0.3f, dt: 0.02f, out var avoiding);

            Assert.IsTrue(avoiding);
            Assert.Less(safe.y, 0f, "Ship inside rock safety radius must move outward away from rock center");
        }

        [Test]
        public void FlightAutopilot_SteadyCruise_CompensatesLinearDrag()
        {
            var self = new Kinematics(Vector2.zero, new Vector2(0f, 10f), 0f, 0f, 0f);
            var cmd = FlightAutopilot.Compute(in self, in BulwarkDynamics, new Vector2(0f, 10f),
                new AimReference(0f, 0f), settings);

            var expectedThrust = (BulwarkDynamics.linearDrag * 10f * BulwarkDynamics.mass) / BulwarkDynamics.forwardAcc;
            Assert.AreEqual(expectedThrust, cmd.thrust, 1e-3f);
            Assert.AreEqual(0f, cmd.strafe, 1e-3f);
            Assert.AreEqual(0f, cmd.yawTorque, 1e-3f);
        }

        [Test]
        public void FormationStation_IncludesLocalVelocity_AndIgnoresShapeTeleports()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            var station = new FormationStation(frame, Vector2.zero);

            station.MoveTo(new Vector2(10f, 0f), 1.0f);
            station.MoveTo(new Vector2(10.5f, 0f), 1.1f);
            var swinging = station.Snapshot(1.1f);
            Assert.AreEqual(5f, swinging.vel.x, 1e-3f, "Continuous local motion must feed into snapshot velocity");
            Assert.AreEqual(0f, swinging.vel.y, 1e-3f);

            // Discontinuous shape teleport (20u in 0.02s = 1000 u/s) must not inject a spike.
            station.MoveTo(new Vector2(-10f, 0f), 1.12f);
            var teleported = station.Snapshot(1.12f);
            Assert.AreEqual(0f, teleported.vel.x, 1e-3f);
            Assert.AreEqual(0f, teleported.vel.y, 1e-3f);
        }

        [Test]
        public void BlindFlightTrial_DrawsBalancedPairs_AndWritesJsonlLog()
        {
            var dir = Path.Combine(Path.GetTempPath(), "blind-trial-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var prevMode = FlightControllerPolicy.ActiveMode;
            try
            {
                var trial = new BlindFlightTrial(Path.Combine(dir, "run-records.jsonl"), seed: 7);
                var arms = new List<FlightControllerMode>();
                for (var i = 0; i < 6; i++)
                {
                    var arm = trial.BeginRun();
                    arms.Add(arm);
                    Assert.AreEqual(arm, FlightControllerPolicy.ActiveMode);
                    Assert.IsTrue(trial.RecordRun(DateTime.UtcNow, "died", 1, 5, 60f, new[] { "bastion" }));
                }

                for (var pair = 0; pair < 6; pair += 2)
                {
                    Assert.AreNotEqual(arms[pair], arms[pair + 1],
                        $"Pair {pair / 2} must contain one of each controller arm");
                }

                var lines = File.ReadAllLines(trial.LogPath);
                Assert.AreEqual(6, lines.Length);
                var parsed = JsonUtility.FromJson<BlindTrialRow>(lines[0]);
                Assert.AreEqual(1, parsed.runNumber);
                Assert.AreEqual("died", parsed.outcome);
                Assert.IsTrue(parsed.arm == "deterministic" || parsed.arm == "mpc");
            }
            finally
            {
                FlightControllerPolicy.ActiveMode = prevMode;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
#endif
