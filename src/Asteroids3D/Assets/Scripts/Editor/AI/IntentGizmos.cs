using AI.Navigation.MPC;
using Diagnostics;
using Substrate;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace AI
{
    /// <summary>The intent sentence as the solver resolved it this tick: one element per armed slot, anchored to the bound anchor, with |weight| driving visibility so near-zero slots vanish. Geometry comes from the solver's own step-0 resolution (Cost.EvalContext), never a drawer-side reconstruction — what draws is what the MPC chases (#481). The readout row prints the held sentence, so hand-authored rows read the same as a policy's.</summary>
    [InitializeOnLoad]
    internal static class IntentGizmos
    {
        static IntentGizmos() =>
            GizmoView.Register(typeof(AIFlight), "intent", "Intent Sentence",
                "armed sentence slots on their resolved anchor + sentence readout", "Steering");

        private const float MinVisibleWeight = 0.05f;
        private const float AimRayLength = 3f;
        private const float PosMarkerHalf = 0.5f;
        private const float DottedScreenSize = 4f;

        // One ring radius per slot so slots on the shared anchor read as concentric, not overdrawn.
        private const float AimRingRadius = 1.9f;
        private const float PosRingRadius = 2.3f;

        private static readonly Color AimColor = new(1f, 0.1f, 0.8f);
        private static readonly Color PosColor = new(1f, 0.55f, 0.1f);
        private static readonly Vector3 PlaneNormal = GamePlane.Rotation * Vector3.forward;

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AIFlight))]
        private static void Draw(AIFlight flight, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AIFlight), "intent") || !GizmoView.InScope(flight)) return;
            if (!Application.isPlaying || flight.context == null) return;
            var nav = flight.Navigator;
            if (nav == null || nav.solver == null || nav.mpc == null) return;

            var sentence = nav.sentence;
            if (!sentence.AnyArmed) return;
            var s0 = nav.lastInitialState;
            var input = nav.solver.BuildCostInput(nav.CostVelocityReference, nav.enemyPos, nav.enemyVel,
                nav.enemyYaw, nav.enemyYawRate, nav.projectileSpeed, s0.vel, sentence, nav.costAimReference);
            var ctx = Cost.EvalContext.Create(s0, input, nav.config, 0);
            var shipPos = Plane(s0.pos);

            if (sentence.aim.armed) DrawAim(nav, shipPos, sentence.aim, ctx);
            if (sentence.pos.armed) DrawPos(nav, shipPos, sentence.pos, ctx);
            DrawReadout(flight, shipPos, s0, sentence, ctx);
        }

        private static void DrawAim(Navigator nav, Vector2 shipPos, in AimSlot aim, in Cost.EvalContext ctx)
        {
            if (Mathf.Abs(aim.weight) < MinVisibleWeight || float.IsNaN(ctx.facingTarget)) return;
            var color = Weighted(AimColor, aim.weight);
            ThickLine(shipPos, shipPos + FacingDir(ctx.facingTarget) * AimRayLength, color, aim.weight);
            if (AnchorPosition(nav, out var anchor))
                Ring(anchor, AimRingRadius, color);
        }

        private static void DrawPos(Navigator nav, Vector2 shipPos, in PosSlot pos, in Cost.EvalContext ctx)
        {
            if (Mathf.Abs(pos.weight) < MinVisibleWeight || ctx.posWeightScale == 0f) return;
            var color = Weighted(PosColor, pos.weight);
            var point = Plane(ctx.posPoint);

            Cross(point, PosMarkerHalf, color, pos.weight);
            if (ctx.posSetpoint > 0.05f) Ring(point, ctx.posSetpoint, color);
            if (pos.weight > 0f) ThickLine(shipPos, point, color, pos.weight);
            else DottedLine(shipPos, point, color);
            if (AnchorPosition(nav, out var anchor))
                Ring(anchor, PosRingRadius, color);
        }

        private static void DrawReadout(AIFlight flight, Vector2 shipPos, State s0,
            in IntentSentence sentence, in Cost.EvalContext ctx)
        {
            var text = "";
            if (sentence.aim.armed)
                text += $"AIM w{sentence.aim.weight:+0.00;-0.00} φ{sentence.aim.offsetRad * Mathf.Rad2Deg:+0;-0}°\n";
            if (sentence.pos.armed)
                text += $"POS/{F(sentence.pos.frame)} w{sentence.pos.weight:+0.00;-0.00} r{sentence.pos.offsetR:F1} θ{sentence.pos.offsetThetaRad * Mathf.Rad2Deg:+0;-0}° s{sentence.pos.setpoint:F1}\n";

            var nose = float.IsNaN(ctx.facingTarget)
                ? "-"
                : Mathf.Abs(Mathf.DeltaAngle(ctx.facingTarget * Mathf.Rad2Deg, s0.yaw * Mathf.Rad2Deg)).ToString("F0") + "°";
            var combat = flight.context.Senses;
            var range = combat != null && combat.HasTarget
                ? Vector2.Distance(shipPos, combat.TargetPos).ToString("F1")
                : "-";
            text += $"Rng {range}  Nose {nose}";

            ShipReadout.Draw(shipPos, ShipReadoutRow.Policy, text, Color.white);
        }

        private static string F(ReferentFrame frame) => frame switch
        {
            ReferentFrame.Facing => "F",
            ReferentFrame.Velocity => "V",
            _ => "P",
        };

        private static bool AnchorPosition(Navigator nav, out Vector2 pos)
        {
            pos = Plane(nav.enemyPos);
            return !float.IsNaN(nav.enemyYaw);
        }

        private static Color Weighted(Color color, float weight)
        {
            color.a = 0.25f + 0.75f * Mathf.Min(Mathf.Abs(weight), 1f);
            return color;
        }

        private static void ThickLine(Vector2 a, Vector2 b, Color color, float weight)
        {
            Handles.color = color;
            Handles.DrawLine(GamePlane.PlanePointToWorld(a), GamePlane.PlanePointToWorld(b),
                1f + 3f * Mathf.Min(Mathf.Abs(weight), 1f));
        }

        private static void DottedLine(Vector2 a, Vector2 b, Color color)
        {
            Handles.color = color;
            Handles.DrawDottedLine(GamePlane.PlanePointToWorld(a), GamePlane.PlanePointToWorld(b), DottedScreenSize);
        }

        private static void Cross(Vector2 center, float half, Color color, float weight)
        {
            ThickLine(center + new Vector2(-half, -half), center + new Vector2(half, half), color, weight);
            ThickLine(center + new Vector2(-half, half), center + new Vector2(half, -half), color, weight);
        }

        private static void Ring(Vector2 center, float radius, Color color)
        {
            Handles.color = color;
            Handles.DrawWireDisc(GamePlane.PlanePointToWorld(center), PlaneNormal, radius);
        }

        private static Vector2 Plane(float2 p) => new(p.x, p.y);

        // MPC facing convention: fwd = (-sin(yaw), cos(yaw)), yaw in radians.
        private static Vector2 FacingDir(float yaw) => new(-Mathf.Sin(yaw), Mathf.Cos(yaw));
    }
}
