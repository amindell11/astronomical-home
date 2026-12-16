#if UNITY_EDITOR
using AI.Navigation.MPC;
using AI.Scanning;
using AI.Strategy;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>Flies the leaving intents closed-loop through the planner, on every MPC settings asset that flies a squad ring.</summary>
    [Category("MPC")]
    public class MpcIntentSentenceEditModeTests
    {
        private const string SettingsFolder = "Assets/Settings/AI/MPC";
        private const string VeilSettingsPath = SettingsFolder + "/MpcSettings_Veil.asset";
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const float Dt = 0.1f;
        private const float EscapeAuthority = 5f;
        private static readonly ShipId EnemyId = new(1);

        private Dynamics dynamics;

        [SetUp]
        public void SetUp()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");
            dynamics = ship.ResolveStats().Dynamics;
        }

        // The enemy sits still at the origin, its nose on +Y toward the ship.
        private State Leave(MpcSettings settings, State ship, SquadMod stance, ObstacleScan rocks, float seconds)
        {
            NavObjective leaving = NavObjective.Anchored(EnemyId)
                .Position(0f, 0f, 0f, -EscapeAuthority).Facing(0f, 0f).Squad(in stance);
            using var mpc = new Mpc(settings, dynamics, 7u);
            for (var t = 0f; t < seconds; t += Dt)
            {
                var inputs = new MpcInputs
                {
                    kinematics = new Kinematics(new Vector2(ship.pos.x, ship.pos.y), new Vector2(ship.vel.x, ship.vel.y),
                        ship.yaw * Mathf.Rad2Deg, ship.yawRate * Mathf.Rad2Deg, 0f),
                    dt = Dt,
                    velocityReference = new float2(float.NaN, float.NaN),
                    enemyPos = float2.zero,
                    enemyYaw = 0f,
                    enemyDynamics = dynamics,
                    sentence = leaving.sentence,
                    obstacleScan = rocks,
                    enableObstacleAvoidance = rocks.count > 0,
                };
                var r = mpc.Plan(in inputs);
                ship = Model.Step(ship, new Control { thrust = r.thrust, strafe = r.strafe, yawTorque = r.yawTorque },
                    dynamics, Dt);
            }
            return ship;
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(270f)]
        public void AWithdrawingShip_OpensTheRange_WhicheverWayItStartsFacing(float yawDeg)
        {
            const float startRange = 15f;
            var flown = 0;
            foreach (var guid in AssetDatabase.FindAssets($"t:{nameof(MpcSettings)}", new[] { SettingsFolder }))
            {
                var settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (settings.wSquadRing <= 0f) continue;
                flown++;
                var start = new State { pos = new float2(0f, startRange), yaw = yawDeg * Mathf.Deg2Rad };
                var end = Leave(settings, start, SquadMod.Withdraw, default, seconds: 4f);
                Assert.That(math.length(end.pos), Is.GreaterThan(startRange + 10f), settings.name);
            }
            Assert.That(flown, Is.GreaterThan(0), "some settings asset flies a squad ring");
        }

        [Test]
        public void AWithdrawingVeil_TakesCoverBehindTheRock_AndAJumpingOneRunsPastIt()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MpcSettings>(VeilSettingsPath);
            Assert.That(settings, Is.Not.Null, $"Missing MPC settings at {VeilSettingsPath}");
            var rock = new float2(4f, 32f);
            var rocks = new ObstacleScan(new[] { new DetectedObstacle(new Vector3(rock.x, rock.y, 0f), 3f, null, isAsteroid: true) }, 1);
            var start = new State { pos = new float2(0f, 20f) };

            var hidden = Leave(settings, start, SquadMod.Withdraw, rocks, seconds: 6f).pos;
            Assert.That(math.dot(hidden - rock, -rock), Is.LessThan(0f), "it ends on the rock's far side from the enemy");
            Assert.That(math.distance(hidden, rock), Is.LessThan(18f), "and stays by the rock");

            var gone = Leave(settings, start, SquadMod.JumpOut, rocks, seconds: 6f).pos;
            Assert.That(math.distance(gone, rock), Is.GreaterThan(25f), "leaving the fight, the rock does not hold it");
        }
    }
}
#endif
