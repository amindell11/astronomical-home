#if UNITY_EDITOR
using System.Collections.Generic;
using AI.Scanning;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Guards <see cref="ObstacleSelection.KeepNearest"/>, the fixed-capacity obstacle cull: in a
    /// dense field a ship must keep the near rocks, whatever order the field scan hands them over.
    /// </summary>
    [Category("AI")]
    public class ObstacleSelectionEditModeTests
    {
        private static DetectedObstacle At(float x, float y) =>
            new DetectedObstacle(new Vector3(x, y, 0f), 1f, null);

        [Test]
        public void KeepNearest_OverCapacity_KeepsNearest_DropsFar_RegardlessOfScanOrder()
        {
            // The far rocks are scanned first and the near ones last.
            var candidates = new List<DetectedObstacle>
            {
                At(100f, 0f), At(0f, 120f), At(-140f, 0f), At(0f, -110f), At(90f, 90f), At(-80f, 80f),
                At(3f, 0f), At(0f, 2f), At(-1f, 0f), At(0f, -4f),
            };

            var dst = new DetectedObstacle[4];
            Assert.AreEqual(4, ObstacleSelection.KeepNearest(candidates, Vector2.zero, dst), "should fill the buffer");
            Assert.That(System.Array.ConvertAll(dst, rock => rock.position.magnitude),
                Is.EqualTo(new[] { 1f, 2f, 3f, 4f }).Within(1e-4f), "the four nearest rocks are kept, nearest first");
        }

        [Test]
        public void KeepNearest_WithRoomForAll_StillPutsTheNearestFirst()
        {
            var candidates = new List<DetectedObstacle> { At(60f, 0f), At(0f, -30f), At(2f, 0f) };

            var dst = new DetectedObstacle[8];
            var kept = ObstacleSelection.KeepNearest(candidates, Vector2.zero, dst);
            System.Array.Resize(ref dst, kept);
            Assert.That(System.Array.ConvertAll(dst, rock => rock.position.magnitude),
                Is.EqualTo(new[] { 2f, 30f, 60f }).Within(1e-4f));
        }
    }
}
#endif
