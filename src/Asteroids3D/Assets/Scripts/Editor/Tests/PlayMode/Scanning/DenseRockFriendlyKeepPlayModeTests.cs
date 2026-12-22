#if UNITY_EDITOR
using System.Collections;
using AI.Navigation.MPC;
using AI.Scanning;
using NUnit.Framework;
using Substrate;
using Tests.PlayMode.Common;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Scanning
{
    [Category("AI")]
    public class DenseRockFriendlyKeepPlayModeTests : AIIntegrationFixture
    {
        private const int RockCount = 40;
        private const float AllyRange = 5f;
        private const float RockRange = 12f;
        private const int ScanSteps = 10;

        private SolverBuffers solver;

        public override void TearDown()
        {
            solver?.Dispose();
            solver = null;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator DenseElongatedRocks_KeepNearbyFriendlyInSolverObstacles()
        {
            ObstacleField.Inner = new ElongatedRockField(RockCount, RockRange);
            var (self, cmdr) = CreateAIShip(Vector3.zero, team: 0);
            var (ally, _) = CreateAIShip(GamePlane.PlanePointToWorld(new Vector2(AllyRange, 0f)), team: 0);
            Assert.IsTrue(registry.IsFriendly(self.Id, ally.Id));

            var settings = cmdr.Navigator.mpcSettings;
            Assert.IsTrue(settings, "the live pilot carries MPC settings");
            Assert.IsTrue(settings.multiSphereObstacles, "live settings expand elongated rocks into lobes");

            ObstacleScan scan = default;
            var scannedRocks = 0;
            var scannedLobes = 0;
            var scannedFriendly = false;
            for (var step = 0; step < ScanSteps; step++)
            {
                yield return new WaitForFixedUpdate();
                scan = cmdr.Scout.ObstacleScan;
                scannedRocks = 0;
                scannedLobes = 0;
                scannedFriendly = false;
                for (var i = 0; i < scan.count; i++)
                {
                    var obs = scan.buffer[i];
                    if (obs.isFriendly && obs.shipId == ally.Id) scannedFriendly = true;
                    if (!obs.isAsteroid) continue;
                    scannedRocks++;
                    scannedLobes += obs.lobeCount;
                }
                if (scannedFriendly && scannedRocks == RockCount) break;
            }

            Assert.IsTrue(scannedFriendly, "the real scan includes the nearby friendly");
            Assert.AreEqual(RockCount, scannedRocks, "the real scan includes every elongated rock");
            Assert.Greater(scannedLobes, 0, "each scanned rock carries lobes");

            var dynamics = cmdr.Navigator.dynamics;
            var cfg = settings.ToConfig();
            cfg.ApplyDynamics(in dynamics);
            solver = new SolverBuffers(0u);
            var inputs = new MpcInputs
            {
                velocityReference = new float2(5f, 0f),
                enemyYaw = float.NaN,
                obstacleScan = scan,
                enableObstacleAvoidance = true,
            };
            solver.Load(new State { pos = float2.zero }, in inputs, in cfg, settings);

            var asteroidRows = 0;
            var friendlyRows = 0;
            for (var i = 0; i < solver.ObstacleCount; i++)
            {
                var row = solver.Obstacles[i];
                if (row.isAsteroid != 0) asteroidRows++;
                if (row.isFriendly != 0) friendlyRows++;
            }

            Assert.Less(asteroidRows, scannedLobes, "premise: elongated rocks overflowed the solver row cap");
            Assert.Greater(friendlyRows, 0, "a nearby friendly stays in the solver obstacle list when rocks overflow");
        }

        private sealed class ElongatedRockField : IObstacleField
        {
            private readonly DetectedObstacle[] rocks;

            public ElongatedRockField(int count, float range)
            {
                rocks = new DetectedObstacle[count];
                for (var i = 0; i < count; i++)
                {
                    var angle = i * (Mathf.PI * 2f / count);
                    var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * range;
                    var world = GamePlane.PlanePointToWorld(center);
                    var lobe0 = new DetectedObstacle.PlaneCircle(center + new Vector2(-1.5f, 0f), 1f);
                    var lobe1 = new DetectedObstacle.PlaneCircle(center + new Vector2(1.5f, 0f), 1f);
                    var lobe2 = new DetectedObstacle.PlaneCircle(center + new Vector2(0f, 1.5f), 1f);
                    rocks[i] = new DetectedObstacle(world, 2.5f, null, lobe0, lobe1, lobe2, 3);
                }
            }

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer)
            {
                if (buffer == null || buffer.Length == 0) return 0;
                var n = 0;
                for (var i = 0; i < rocks.Length && n < buffer.Length; i++)
                {
                    var rock = rocks[i];
                    if (Mathf.Abs(rock.position.x - centerPlane.x) > halfExtent
                        || Mathf.Abs(rock.position.y - centerPlane.y) > halfExtent) continue;
                    buffer[n++] = rock;
                }
                return n;
            }

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) => false;
        }
    }
}
#endif
