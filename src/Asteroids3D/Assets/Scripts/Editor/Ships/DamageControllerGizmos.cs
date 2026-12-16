using Damage;
using Diagnostics;
using UnityEditor;
using UnityEngine;
using Substrate;
using static Diagnostics.PlaneGizmos;

namespace Ships.Damage
{
    /// <summary>Filled shield/health bars in plane space, plus their numeric readout. The serialized maxima carry the bars in edit mode, where <see cref="DamageController"/>'s pools do not exist yet.</summary>
    [InitializeOnLoad]
    internal static class DamageControllerGizmos
    {
        static DamageControllerGizmos() =>
            GizmoView.Register(typeof(DamageController), "health", "Shield & Health Bars",
                "filled shield/health bars + numeric readout", "Combat");

        private const float BaseOffset = 2f;
        private const float BarWidth = 3.5f;
        private const float BarHeight = 0.25f;
        // Without the gap, filled tracks abut and read as one two-tone block.
        private const float BarSpacing = BarHeight * 1.6f;

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(DamageController))]
        private static void DrawHealthBars(DamageController damage, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(DamageController), "health") || !GizmoView.InScope(damage)) return;
            var ship = damage.GetComponentInParent<Ship>();
            if (!ship) return;

            var shieldBar = GamePlane.WorldPointToPlane(damage.transform.position) + new Vector2(0f, BaseOffset);
            DrawBar(shieldBar, Pct(damage.Shield, damage.maxShield), Color.gray, Color.cyan);
            DrawBar(shieldBar + new Vector2(0f, BarSpacing), Pct(damage.Health, damage.maxHealth),
                Color.red, Color.green);

            var subject = Application.isPlaying
                ? ship.Kinematics.pos
                : GamePlane.WorldPointToPlane(ship.transform.position);
            ShipReadout.Draw(subject, ShipReadoutRow.Shield,
                $"Shield: {Current(damage.Shield, damage.maxShield):F1}/{damage.maxShield:F1}", Color.white);
            ShipReadout.Draw(subject, ShipReadoutRow.Health,
                $"Health: {Current(damage.Health, damage.maxHealth):F1}/{damage.maxHealth:F1}", Color.white);
        }

        // Pools are built in Awake; before that the serialized maximum is the only truth.
        private static float Pct(Resource pool, float max) => pool != null ? pool.Pct : max > 0f ? 1f : 0f;

        private static float Current(Resource pool, float max) => pool != null ? pool.CurrentValue : max;

        private static void DrawBar(Vector2 center, float pct, Color track, Color fill)
        {
            var min = center - new Vector2(BarWidth * 0.5f, BarHeight * 0.5f);
            Fill(min, min + new Vector2(BarWidth, BarHeight), track);
            if (pct > 0f) Fill(min, min + new Vector2(BarWidth * pct, BarHeight), fill);
        }
    }
}
