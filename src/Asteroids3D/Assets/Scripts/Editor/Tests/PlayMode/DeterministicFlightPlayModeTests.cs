#if UNITY_EDITOR
using System.Collections;
using AI.Formations;
using AI.Jobs;
using AI.Navigation.Flight;
using Movement;
using NUnit.Framework;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    [TestFixture]
    [Category("AI")]
    public class DeterministicFlightPlayModeTests : AIIntegrationFixture
    {
        protected override bool AccelerateTime => true;

        [UnityTest]
        public IEnumerator HoldStation_DistantSlot_ConvergesCrisplyAndAimsAtTarget()
        {
            var (ship, flight) = CreateAIShip(new Vector3(-30f, 0f, 0f), team: 0, aimSettings: TestAimSettings.Perfect);
            var (target, targetFlight) = CreateAIShip(new Vector3(0f, 25f, 0f), team: 1);
            targetFlight.enabled = false;
            target.Body.isKinematic = true;

            flight.Navigator.ControllerOverride = FlightControllerMode.Deterministic;
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, Time.time);
            var station = new FormationStation(frame, Vector2.zero);
            flight.InstallBrain<ScriptedBrain>().decision =
                HoldStation.Fly(target.Id, station, 1f, 0.1f, 0.3f, engages: false);

            var steps = Mathf.CeilToInt(5.0f / Time.fixedDeltaTime);
            var sawTransit = false;
            for (var i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
                if (flight.Navigator.deterministic.LastStage == FlightStage.Transit)
                    sawTransit = true;
            }

            var finalDist = Vector2.Distance(ship.Kinematics.pos, Vector2.zero);
            var noseErr = Vector2.Angle(ship.Kinematics.Forward, target.Kinematics.pos - ship.Kinematics.pos);
            Assert.IsTrue(sawTransit, "A ship 30u from its slot must use Transit mode to sprint in");
            Assert.Less(finalDist, 1.5f, $"Ship must converge onto its slot within 5s (was {finalDist:F2}u)");
            Assert.Less(noseErr, 12f, $"Settled ship must hold nose on target (was {noseErr:F1} deg)");
        }

        [UnityTest]
        public IEnumerator HoldStation_MovingAndSwingingSlot_TracksWithoutLag()
        {
            var (ship, flight) = CreateAIShip(new Vector3(8f, 0f, 0f), team: 0, aimSettings: TestAimSettings.Perfect);
            var (target, targetFlight) = CreateAIShip(new Vector3(0f, 80f, 0f), team: 1);
            targetFlight.enabled = false;
            target.Body.isKinematic = true;

            flight.Navigator.ControllerOverride = FlightControllerMode.Deterministic;
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, Time.time);
            var station = new FormationStation(frame, new Vector2(8f, 0f));
            station.MoveTo(new Vector2(8f, 0f), Time.time);
            flight.InstallBrain<ScriptedBrain>().decision =
                HoldStation.Fly(target.Id, station, 1f, 0.1f, 0.3f, engages: false);

            var start = Time.time;
            var worstErrAfterWarmup = 0f;
            var worstInfo = "";
            var steps = Mathf.CeilToInt(4.5f / Time.fixedDeltaTime);
            for (var i = 0; i < steps; i++)
            {
                var now = Time.time;
                var elapsed = now - start;
                frame.Advance(now, new Vector2(0f, 80f), 0f, maxSpeed: 8f, maxTurnDeg: 0f);
                var angleRad = Mathf.Min(50f, 20f * elapsed) * Mathf.Deg2Rad;
                var local = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)) * 8f;
                station.MoveTo(local, now);

                yield return new WaitForFixedUpdate();
                if (elapsed > 3.0f)
                {
                    var slotWorld = frame.ToWorld(local, Time.time);
                    var err = Vector2.Distance(ship.Kinematics.pos, slotWorld);
                    if (err > worstErrAfterWarmup)
                    {
                        worstErrAfterWarmup = err;
                        var c = flight.Navigator.deterministic;
                        worstInfo = $"t={elapsed:F2} ship={ship.Kinematics.pos} vel={ship.Kinematics.vel} slot={slotWorld} des={c.LastDesiredVelocity} safe={c.LastSafeVelocity} stage={c.LastStage}";
                    }
                }
            }

            Assert.Less(worstErrAfterWarmup, 2.5f,
                $"Ship must ride a moving, swinging slot closely (worst err {worstErrAfterWarmup:F2}u | {worstInfo})");
        }
    }
}
#endif
