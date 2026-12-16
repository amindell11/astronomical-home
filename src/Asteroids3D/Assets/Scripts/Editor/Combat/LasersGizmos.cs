using Combat.Weapons.Arsenal;
using Diagnostics;
using Ships;
using UnityEditor;
using UnityEngine;
using Substrate;
using static Diagnostics.PlaneGizmos;

namespace Combat.Weapons
{
    /// <summary>Laser-bank heat as a filled bar off the ship's right flank, so it stays on the same side as the ship turns, plus the numeric readout.</summary>
    [InitializeOnLoad]
    internal static class LasersGizmos
    {
        static LasersGizmos() =>
            GizmoView.Register(typeof(Lasers), "heat", "Laser Heat",
                "cyan→red heat bar off the ship's flank + readout", "Combat");

        private const float FlankOffset = 1.5f;
        private const float BarLength = 1f;
        private const float BarWidth = 0.3f;

        private static readonly Color Track = new(0.5f, 0.5f, 0.5f, 0.5f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(Lasers))]
        private static void DrawHeatBar(Lasers lasers, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(Lasers), "heat") || !GizmoView.InScope(lasers)) return;
            if (!Application.isPlaying || !lasers.Heat) return;
            var ship = lasers.GetComponentInParent<Ship>();
            if (!ship) return;

            var shipTransform = ship.transform;
            var foot = GamePlane.WorldPointToPlane(shipTransform.position + shipTransform.right * FlankOffset);
            var pct = lasers.Heat.HeatPct;

            var min = foot - new Vector2(BarWidth * 0.5f, 0f);
            Fill(min, min + new Vector2(BarWidth, BarLength), Track);
            if (pct > 0f) Fill(min, min + new Vector2(BarWidth, BarLength * pct), Color.Lerp(Color.cyan, Color.red, pct));

            ShipReadout.Draw(ship.Kinematics.pos, ShipReadoutRow.Heat,
                $"Heat: {lasers.Heat.CurrentHeat:F0}/{lasers.Heat.MaxHeat:F0}", Color.white);
        }
    }
}
