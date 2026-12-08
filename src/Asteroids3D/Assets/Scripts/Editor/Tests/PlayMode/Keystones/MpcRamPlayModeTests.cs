#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Navigation;
using AI.Navigation.MPC;
using AI.Strategy;
using Damage;
using Movement;
using NUnit.Framework;
using AI.Pilots;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Substrate;
using Tests.PlayMode.Common;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("AI")]
    public class MpcRamPlayModeTests : AIIntegrationFixture
    {
        private const string BulwarkPath = "Assets/Prefabs/Ships/Bulwark.prefab";
        private const string VanguardPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string AgentPilotSettingsPath = "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset";
        private const float SimSeconds = 20f;
        private const float TargetRadius = 1.2f;
        private const float ReachTolerance = 0.5f;
        // Outlasts the Bulwark's guns for SimSeconds, so only a ram can end the run.
        private const float TargetHealth = 10000f;
        private const int PacingSteps = 600;
        private const float TrajectoryTolerance = 1e-3f;
        private static readonly float[] FramePacings = { 0.005f, 0.0125f, 0.02f, 0.04f };

        private readonly List<Ship> spawned = new();

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (var ship in spawned)
                if (ship) Object.DestroyImmediate(ship.gameObject);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ScriptedBulwark_LandsTheRamTheSolverFires_AndFliesAtTheTargetWhileTheRamIsLive()
        {
            var (target, bulwark, flight) = SpawnDuel();
            var rammed = new List<AppliedDamage>();
            target.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Collision) rammed.Add(hit); };
            var ram = (RamDash)bulwark.Keystone;

            var exemptWhileLive = true;
            var seenActivations = 0;
            var steps = Mathf.CeilToInt(SimSeconds / Time.fixedDeltaTime);
            for (var i = 0; i < steps && rammed.Count == 0; i++)
            {
                yield return new WaitForFixedUpdate();
                // The flight steers before the kit activates, so it first sees the ram seeking one tick later.
                var activatedThisTick = ram.Activations != seenActivations;
                seenActivations = ram.Activations;
                if (ram.SeeksContact && !activatedThisTick && flight.Navigator.AvoidanceExempt != target.Id) exemptWhileLive = false;
            }

            Assert.That(rammed, Is.Not.Empty, "a ram the solver fired landed on the target");
            Assert.That(rammed[0].Info.AttackerId, Is.EqualTo(bulwark.Id));
            Assert.That(ram.PaidActivations, Is.GreaterThan(0));
            Assert.That(exemptWhileLive, Is.True, "the navigator left the target out of its obstacles while the ram was seeking");
        }

        [UnityTest]
        public IEnumerator ScriptedBulwark_FliesOneTrajectory_AtEveryFramePacing()
        {
            List<Vector2> referencePos = null;
            List<float> referenceYaw = null;
            foreach (var pacing in FramePacings)
            {
                // At least one frame: a ship spawned mid-batch skips that frame's remaining fixed steps.
                for (var preRoll = 1; preRoll <= 2; preRoll++)
                {
                    Time.captureDeltaTime = pacing;
                    yield return new WaitForFixedUpdate();
                    for (var frame = 0; frame < preRoll; frame++)
                        yield return null;

                    var (target, bulwark, _) = SpawnDuel();
                    var positions = new List<Vector2>(PacingSteps);
                    var yaws = new List<float>(PacingSteps);
                    for (var step = 0; step < PacingSteps; step++)
                    {
                        yield return new WaitForFixedUpdate();
                        positions.Add(bulwark.Kinematics.pos);
                        yaws.Add(bulwark.Kinematics.yaw);
                    }

                    registry.ActiveShips.Remove(target);
                    registry.ActiveShips.Remove(bulwark);
                    spawned.Remove(target);
                    spawned.Remove(bulwark);
                    Object.DestroyImmediate(target.gameObject);
                    Object.DestroyImmediate(bulwark.gameObject);
                    Projectiles.ReturnAllToPool();

                    if (referencePos == null)
                    {
                        referencePos = positions;
                        referenceYaw = yaws;
                        continue;
                    }

                    Assert.That(positions.Count, Is.EqualTo(referencePos.Count),
                        $"pacing {pacing} pre-roll {preRoll}: {positions.Count} steps vs {referencePos.Count}");
                    for (var step = 0; step < positions.Count; step++)
                    {
                        var posDelta = Vector2.Distance(positions[step], referencePos[step]);
                        var yawDelta = Mathf.Abs(Mathf.DeltaAngle(yaws[step], referenceYaw[step]));
                        if (posDelta <= TrajectoryTolerance && yawDelta <= TrajectoryTolerance) continue;
                        Assert.Fail(
                            $"pacing {pacing} pre-roll {preRoll} step {step}: " +
                            $"pos {positions[step]} vs {referencePos[step]}, yaw {yaws[step]} vs {referenceYaw[step]}");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator RolloutReach_MatchesTheLiveRam_FromRest()
        {
            var bulwark = Object.Instantiate(TestAssets.Load<Ship>(BulwarkPath), Vector3.zero, GamePlane.Rotation);
            spawned.Add(bulwark);
            bulwark.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            var ram = (RamDash)bulwark.Keystone;
            var dynamics = bulwark.Dynamics;
            var pack = ActuatorPackBuilder.Build(null, ram, in dynamics, hasAnchor: true,
                engagePrimary: false, engageSecondary: false, KeystoneUse.OnSight, canUseKeystone: true,
                TargetRadius, targetMass: 0f, fireConfidence: 1f, out _);
            var modelReach = ModelReach(in pack, in dynamics, bulwark.Kinematics);

            var start = bulwark.Kinematics.pos;
            var travel = 0f;
            bulwark.Movement.Drive(new FlightInput { keystone = 1f, thrust = 1f });
            yield return new WaitForFixedUpdate();
            for (var i = 0; i < 100 && (ram.Braking || ram.RamLive); i++)
            {
                if (ram.RamLive) travel = Vector2.Distance(start, bulwark.Kinematics.pos);
                bulwark.Movement.Drive(new FlightInput { thrust = 1f });
                yield return new WaitForFixedUpdate();
            }
            var liveReach = travel + bulwark.ShipRadius + pack.targetRadius;

            Assert.That(travel, Is.GreaterThan(0f), "the live ram launched");
            Assert.That(modelReach, Is.EqualTo(liveReach).Within(ReachTolerance),
                "the rollout lands a ram from rest exactly as far out as the live ram reaches");
        }

        private (Ship target, Ship bulwark, AIFlight flight) SpawnDuel()
        {
            var target = Object.Instantiate(TestAssets.Load<Ship>(VanguardPath), GamePlane.PlanePointToWorld(new Vector2(0f, 14f)), GamePlane.Rotation);
            spawned.Add(target);
            target.Initialize(1, 0, Projectiles);
            target.Damage.Health.Configure(TargetHealth);
            registry.ActiveShips.Add(target);

            var bulwark = ShipTestFactory.CreateShip(TestAssets.Load<Ship>(BulwarkPath), TestAssets.LoadTestPilotMpc(), Projectiles,
                team: 0, position: Vector3.zero, rotation: GamePlane.Rotation);
            spawned.Add(bulwark);
            registry.ActiveShips.Add(bulwark);
            var flight = bulwark.GetComponentInChildren<AIFlight>();
            flight.InstallBrain<Pilot>().Configure(target, OpponentArchetype.Aggressor,
                new OpponentDraw { desiredRange = 3f, speedFraction = 0.85f }, jukeSeed: 0, Vector2.zero, borderRadius: 200f);
            flight.SetSensing(registry, null);
            return (target, bulwark, flight);
        }

        // The farthest stationary target, dead ahead of a ship at rest, the rollout scores a ram contact on.
        private static float ModelReach(in ActuatorPack pack, in Dynamics dynamics, Kinematics self)
        {
            var settings = TestAssets.Load<MpcSettings>(AgentPilotSettingsPath);
            var cfg = settings.ToConfig();
            cfg.ApplyDynamics(in dynamics);
            var near = 0f;
            var far = 30f;
            for (var i = 0; i < 24; i++)
            {
                var mid = 0.5f * (near + far);
                if (ModelLands(in pack, in dynamics, in cfg, self, mid)) near = mid;
                else far = mid;
            }
            return near;
        }

        private static bool ModelLands(in ActuatorPack pack, in Dynamics dynamics, in Config cfg, Kinematics self, float distance)
        {
            var enemy = new float2(self.pos.x, self.pos.y) + distance * new float2(self.Forward.x, self.Forward.y);
            var input = new CostInput
            {
                enemyPos = enemy,
                enemyYaw = 0f,
                actuators = pack,
                velocityReference = new float2(float.NaN, float.NaN),
            };
            var rs = Actuators.InitRollout(in pack, enemy, float2.zero);
            var state = new State { pos = new float2(self.pos.x, self.pos.y), yaw = self.yaw };
            var action = new CandidateAction { keystoneFire = 1, keystoneStep = 0 };
            var control = new Control();
            var stepTime = 0f;
            for (var step = 0; step < cfg.horizon && rs.contactScored == 0; step++)
            {
                var stepDt = cfg.StepDt(step);
                Actuators.StepTransition(ref rs, in action, in pack, in state, in control, in dynamics,
                    in input, in cfg, step, stepTime, stepDt, true, out var next, out _, out _, evaluateCosts: false);
                state = next;
                stepTime += stepDt;
            }
            return rs.contactScored != 0;
        }
    }
}
#endif
