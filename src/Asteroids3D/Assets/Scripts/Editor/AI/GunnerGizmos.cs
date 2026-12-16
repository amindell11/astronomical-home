using Combat;
using Diagnostics;
using Ships.Command;
using UnityEditor;
using UnityEngine;
using Combat.Targeting;
using Substrate;
using static Diagnostics.PlaneGizmos;

namespace AI
{
    /// <summary>Where the gunner is aiming and whether the shot is clear: gunner-to-target line, target marker, aim ray, and fire-point line of sight.</summary>
    [InitializeOnLoad]
    internal static class GunnerGizmos
    {
        static GunnerGizmos() =>
            GizmoView.Register(typeof(Gunner), "aim", "Gunner Aim",
                "gunner-to-target line, target marker, aim ray + fire-point LOS", "Combat");

        private const float AimRayLength = 5f;
        private const float FirePointRadius = 0.5f;

        private static readonly Vector2 TargetMarkerHalfSize = new(1f, 1f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(Gunner))]
        private static void Draw(Gunner gunner, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(Gunner), "aim") || !GizmoView.InScope(gunner)) return;
            if (!Application.isPlaying || !gunner.HasTarget) return;

            var target = GamePlane.WorldPointToPlane(gunner.Target);
            DrawTargeting(GamePlane.WorldPointToPlane(gunner.transform.position), target);
            DrawLineOfSight(gunner, target);
        }

        private static void DrawTargeting(Vector2 pos, Vector2 target)
        {
            Line(pos, target, Color.gray);
            Box(target, TargetMarkerHalfSize, Color.red);

            var toTarget = target - pos;
            if (toTarget.sqrMagnitude < 1e-8f) return;
            Line(pos, pos + toTarget.normalized * AimRayLength, Color.red);
        }

        private static void DrawLineOfSight(Gunner gunner, Vector2 target)
        {
            var sight = gunner.weapons?.Sight(WeaponSlot.Primary);
            if (sight == null) return;

            var firePos = sight.FirePoint;
            var firePlane = GamePlane.WorldPointToPlane(firePos);
            Line(firePlane, target, TargetingMath.IsLineClear(firePos, gunner.Target) ? Color.green : Color.red);
            Ring(firePlane, FirePointRadius, Color.cyan);
        }
    }
}
