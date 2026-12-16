#if UNITY_EDITOR
using Movement;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>Flies commanded velocities closed-loop through the planner: ahead, abeam, reversed and to a stop.</summary>
    [Category("MPC")]
    public class MpcVelocityReferenceEditModeTests
    {
        private const string MpcSettingsPath = "Assets/Settings/AI/MPC/MpcSettings_AgentPilot.asset";
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";

        private MpcSettings settings;
        private Dynamics dynamics;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(MpcSettingsPath);
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(settings, Is.Not.Null, $"Missing MPC settings at {MpcSettingsPath}");
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");
            dynamics = ship.ResolveStats().Dynamics;
        }

        // The aim reference pins a held nose at yaw 0, leaving abeam to strafe.
        private static MpcInputs VelocityInputs(float2 vRef, bool noseHeld) => new()
        {
            kinematics = default,
            velocityReference = vRef,
            sentence = noseHeld ? new IntentSentence { aim = new AimSlot { armed = true, weight = 1f } } : default,
            aimReference = noseHeld ? new AimReference(0f, 0f) : AimReference.None,
            enemyYaw = float.NaN,
            obstacleScan = default,
            enableObstacleAvoidance = false,
        };

        // Receding-horizon controller in miniature: re-plan each step and advance the same Model the solver rolls out on. A single plan from rest only sees one horizon of acceleration and drastically under-measures tracking.
        private State Fly(float2 vRef, float2 initialVel = default, bool noseHeld = true)
        {
            using var mpc = new Mpc(settings, dynamics, 0u);
            var cfg = settings.ToConfig();
            cfg.ApplyDynamics(in dynamics);

            var state = new State { vel = initialVel }; // origin, nose +Y (yaw 0)
            for (var i = 0; i < 100; i++)
            {
                var inputs = VelocityInputs(vRef, noseHeld);
                inputs.kinematics = new Kinematics(
                    new Vector2(state.pos.x, state.pos.y), new Vector2(state.vel.x, state.vel.y),
                    state.yaw * Mathf.Rad2Deg, state.yawRate * Mathf.Rad2Deg, 0f);

                var r = mpc.Plan(in inputs);
                var u = new Control { thrust = r.thrust, strafe = r.strafe, yawTorque = r.yawTorque };
                state = Model.Step(state, u, dynamics, cfg.dt);
            }
            return state;
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        public void CommandedVelocity_IsSettledOn_AheadOfTheNoseOrAbeam(float x, float y)
        {
            var command = new float2(x, y) * 0.5f * dynamics.maxSpeed;
            var settled = Fly(command).vel;
            Assert.That(math.distance(settled, command), Is.LessThan(0.1f * math.length(command)),
                "the ship must settle within 10% of the commanded vector");
        }

        [Test]
        public void AFastShip_ToldToGoTheOtherWay_TurnsItsNoseAndReachesTheCommand()
        {
            var speed = 0.8f * dynamics.maxSpeed;
            var command = new float2(0f, -speed);
            var ship = Fly(command, initialVel: new float2(0f, speed), noseHeld: false);

            Assert.That(math.distance(ship.vel, command), Is.LessThan(0.1f * speed), "it reaches the reversed command");
            Assert.That(math.abs(Cost.WrapRadians(ship.yaw - math.PI)), Is.LessThan(0.6f),
                "and flies it nose-first rather than backing up");
        }

        [Test]
        public void ZeroReference_BrakesAMovingShip()
        {
            var v0 = 0.5f * dynamics.maxSpeed;
            var vel = Fly(float2.zero, initialVel: new float2(0f, v0)).vel;

            Assert.That(math.length(vel), Is.LessThan(0.5f * v0),
                "A zero reference is a valid 'stop' command — the loop must brake the ship toward rest.");
        }
    }
}
#endif
