using Diagnostics;
using UnityEditor;
using UnityEngine;
using Utils;
using Substrate;

namespace Game.Player
{
    [InitializeOnLoad]
    internal static class PlayerFlightGizmos
    {
        static PlayerFlightGizmos() =>
            GizmoView.Register(typeof(PlayerFlight), "mouse", "Mouse Aim",
                "red/orange/blue/green facing + plane arrows", "Steering");

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(PlayerFlight))]
        private static void Draw(PlayerFlight flight, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(PlayerFlight), "mouse") || !GizmoView.InScope(flight) ||
                !Application.isPlaying || !flight.playerInput.WantsToRotate) return;

            var position = flight.transform.position;
            const float scale = 3f;

            SuperGizmos.DrawArrow(position, flight.directionToMouse,
                SuperGizmos.HeadType.Sphere, 0.1f * scale, Color.red, scale);

            SuperGizmos.DrawArrow(position, flight.projectedDirection,
                SuperGizmos.HeadType.Cube, 0.08f * scale, Color.orange, scale);

            SuperGizmos.DrawArrow(position, GamePlane.Normal,
                SuperGizmos.HeadType.Cube, 0.05f * scale, Color.blue, scale);

            SuperGizmos.DrawArrow(position, GamePlane.Forward,
                SuperGizmos.HeadType.Cube, 0.06f * scale, Color.green, scale);
        }
    }
}
