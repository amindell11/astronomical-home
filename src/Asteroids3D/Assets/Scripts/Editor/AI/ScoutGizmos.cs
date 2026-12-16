using AI.Scanning;
using Diagnostics;
using UnityEditor;
using UnityEngine;
using Substrate;
using static Diagnostics.PlaneGizmos;

namespace AI
{
    /// <summary>Scout scan envelopes in plane space: the nearby-ship radius ring, the fixed worst-case obstacle query box, and a ring per detected obstacle.</summary>
    [InitializeOnLoad]
    internal static class ScoutGizmos
    {
        static ScoutGizmos() =>
            GizmoView.Register(typeof(Scout), "scan", "Scout Scan",
                "scan-envelope rings, query box + detected-obstacle rings", "Steering");

        private static readonly Color NearbyShips = new(1f, 1f, 0f, 0.2f);
        private static readonly Color QueryBox = new(1f, 0.75f, 0f, 0.15f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(Scout))]
        private static void Draw(Scout scout, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(Scout), "scan") || !GizmoView.InScope(scout)) return;
            if (!Application.isPlaying || scout.obstacleScanner == null) return;

            var pos = GamePlane.WorldPointToPlane(scout.transform.position);
            Ring(pos, scout.nearbyShipRadius, NearbyShips);
            DrawObstacles(scout.obstacleScanner, pos);
        }

        private static void DrawObstacles(ObstacleScanner scanner, Vector2 pos)
        {
            Box(pos, Vector2.one * scanner.HalfExtent, QueryBox);
            for (var i = 0; i < scanner.DetectedCount; i++)
            {
                var obstacle = scanner.DetectedBuffer[i];
                Ring(obstacle.position, obstacle.radius, Color.white);
            }
        }
    }
}
