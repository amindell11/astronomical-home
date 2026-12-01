using AI.Navigation.Flight;
using Diagnostics;
using Substrate;
using UnityEditor;
using UnityEngine;

namespace AI
{
    [InitializeOnLoad]
    internal static class FlightGizmos
    {
        static FlightGizmos() =>
            GizmoView.Register(typeof(AIFlight), "flight", "Flight Controller",
                "deterministic controller vectors: desired velocity (cyan), avoided safe velocity (green), " +
                "actual velocity (yellow), arrival target cross, and flight stage label", "Steering");

        private const float VelocityScale = 0.4f;
        private const float TargetCrossHalf = 0.7f;
        private const float LineThickness = 2f;

        private static readonly Color DesiredColor = new(0f, 0.9f, 1f, 0.85f);
        private static readonly Color SafeColor = new(0.2f, 1f, 0.35f, 0.95f);
        private static readonly Color ActualColor = new(1f, 0.9f, 0.2f, 0.85f);
        private static readonly Color TargetColor = new(1f, 0.55f, 0.1f, 0.9f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AIFlight))]
        private static void Draw(AIFlight flight, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AIFlight), "flight") || !GizmoView.InScope(flight)) return;
            if (!Application.isPlaying || flight.context == null) return;
            var nav = flight.Navigator;
            if (!nav) return;
            var kin = flight.context.Self.Kinematics;
            var pos = kin.pos;

            if (nav.EffectiveControllerMode != FlightControllerMode.Deterministic)
            {
                ShipReadout.Draw(pos, ShipReadoutRow.Policy, "MPC", DesiredColor);
                return;
            }

            if (nav.deterministic == null) return;
            var controller = nav.deterministic;

            DrawArrow(pos, controller.LastDesiredVelocity, DesiredColor);
            DrawArrow(pos, controller.LastSafeVelocity, SafeColor);
            DrawArrow(pos, kin.vel, ActualColor);

            if (controller.HasLastTargetPoint)
            {
                var pt = controller.LastTargetPoint;
                Handles.color = TargetColor;
                Handles.DrawLine(GamePlane.PlanePointToWorld(pt + new Vector2(-TargetCrossHalf, 0f)),
                    GamePlane.PlanePointToWorld(pt + new Vector2(TargetCrossHalf, 0f)), LineThickness);
                Handles.DrawLine(GamePlane.PlanePointToWorld(pt + new Vector2(0f, -TargetCrossHalf)),
                    GamePlane.PlanePointToWorld(pt + new Vector2(0f, TargetCrossHalf)), LineThickness);
            }

            var stageText = controller.LastStage.ToString().ToUpperInvariant();
            ShipReadout.Draw(pos, ShipReadoutRow.Policy,
                $"DET · {stageText}  vDes {controller.LastDesiredVelocity.magnitude:F1}  vSafe {controller.LastSafeVelocity.magnitude:F1}",
                StageColor(controller.LastStage));
        }

        private static void DrawArrow(Vector2 origin, Vector2 velocity, Color color)
        {
            if (velocity.sqrMagnitude < 0.04f) return;
            var tip = origin + velocity * VelocityScale;
            Handles.color = color;
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin), GamePlane.PlanePointToWorld(tip), LineThickness);
        }

        private static Color StageColor(FlightStage stage) => stage switch
        {
            FlightStage.Transit => TargetColor,
            FlightStage.StationKeep => SafeColor,
            FlightStage.Evading => Color.red,
            _ => Color.white,
        };
    }
}
