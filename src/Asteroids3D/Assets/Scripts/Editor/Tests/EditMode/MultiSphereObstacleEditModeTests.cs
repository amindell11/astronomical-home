using AI.Scanning;
using Movement;
using AI.Navigation.MPC;
using NUnit.Framework;
using Unity.Mathematics;

namespace Tests.EditMode
{
    /// <summary>Pins how an elongated rock reaches the solver: as its baked lobe circles, not the fat circle around them, and whole or not at all when the buffer fills.</summary>
    [Category("MPC")]
    public class MultiSphereObstacleEditModeTests
    {
        // Two lobes of radius r at (±d,0), inside a covering circle of radius d+r.
        private const float D = 1.5f;
        private const float R = 1.0f;
        private const float SingleR = D + R;

        private static Dynamics MakeDynamics() => new Dynamics(
            mass: 1f, forwardAcc: 5f, reverseAcc: 5f, maxStrafeAcc: 5f, minStrafeAcc: 5f,
            maxSpeed: 10f, maxYawRate: 180f, yawTorque: 1f, angularDrag: 0.1f,
            linearDrag: 0.1f, yawInertia: 1f, maxBankAngleRad: 0.5f);

        // Builds a K=2 DetectedObstacle with plane lobes at (±d,0); the primary circle is irrelevant to these lobe-row/count assertions, so its world position projects to the origin.
        private static DetectedObstacle Rod(int lobeCount = 2)
        {
            var l0 = new DetectedObstacle.PlaneCircle(new UnityEngine.Vector2(-D, 0f), R);
            var l1 = new DetectedObstacle.PlaneCircle(new UnityEngine.Vector2(D, 0f), R);
            var l2 = new DetectedObstacle.PlaneCircle(new UnityEngine.Vector2(0f, D), R);
            return new DetectedObstacle(UnityEngine.Vector3.zero, SingleR, null, l0, l1, l2, lobeCount);
        }

        // Loads one solve's world so ConvertObstacles fires, then returns the resulting obstacle count.
        private static int RunConvert(DetectedObstacle[] buffer, out ObstacleData firstRow)
        {
            var settings = UnityEngine.ScriptableObject.CreateInstance<MpcSettings>();
            settings.samples = 1;
            settings.horizonSeconds = 0.2f;
            settings.rolloutDt = 0.1f;
            settings.multiSphereObstacles = true;
            var dynamics = MakeDynamics();
            var cfg = settings.ToConfig();
            cfg.ApplyDynamics(in dynamics);

            var solver = new SolverBuffers(0u);
            try
            {
                var inputs = new MpcInputs
                {
                    velocityReference = new float2(5f, 0f),
                    enemyYaw = float.NaN,
                    obstacleScan = new ObstacleScan(buffer, buffer.Length),
                    enableObstacleAvoidance = true,
                };
                solver.Load(new State { pos = float2.zero }, in inputs, in cfg, settings);
                firstRow = solver.Obstacles[0];
                return solver.ObstacleCount;
            }
            finally
            {
                solver.Dispose();
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void ConvertObstacles_K2_Expands_To2Rows_WhenMultiSphere()
        {
            Assert.AreEqual(2, RunConvert(new[] { Rod() }, out _), "a two-lobe rock is two circles");

            Assert.AreEqual(1, RunConvert(new[] { Rod(lobeCount: 1) }, out var row));
            Assert.AreEqual(-D, row.position.x, 1e-5f, "a one-lobe rock is avoided at its lobe");
            Assert.AreEqual(R, row.radius, 1e-5f, "and at the lobe's size, not the covering circle's");
        }

        [Test]
        public void ConvertObstacles_AtomicAdmit_K3RockRejectedWhole_EvenWhenSomeLobesFit()
        {
            // 47 two-lobe rocks fill 94 of 96 rows, one short of a three-lobe rock.
            var buffer = new DetectedObstacle[48];
            for (var i = 0; i < 47; i++) buffer[i] = Rod();
            buffer[47] = Rod(lobeCount: 3);
            Assert.AreEqual(94, RunConvert(buffer, out _), "a rock that does not fit whole must not be half seen");

            buffer[47] = Rod();
            Assert.AreEqual(96, RunConvert(buffer, out _), "one that fits exactly is seen");
        }
    }
}
