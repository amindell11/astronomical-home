using System;
using System.Globalization;
using AI.Pilots;
using AI.Tactics;
using Diagnostics;
using UnityEditor;
using UnityEngine;
using static Diagnostics.PlaneGizmos;

namespace AI
{
    [InitializeOnLoad]
    internal static class SituationGizmos
    {
        static SituationGizmos() =>
            GizmoView.Register(typeof(AIFlight), "situation", "Situation",
                "a ring at the ship and the temper and stance label, with the outlook score and seconds spent withdrawing. "
                + "Orange while withdrawing, jumping out or in a last stand.", "Combat");

        private const float MarkRadius = 2.5f;
        private const int LabelFontSize = 12;

        private static readonly Color StanceLabelColor = new(1f, 0.9f, 0.4f);
        private static readonly Color BreakingLabel = new(1f, 0.55f, 0.08f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AIFlight))]
        private static void Draw(AIFlight flight, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AIFlight), "situation") || !GizmoView.InScope(flight)) return;
            if (!Application.isPlaying || flight.context?.Senses == null) return;

            var pilot = flight.Brain as Pilot;
            if (!pilot || !pilot.AuthoredTemper || !flight.context.Senses.HasTarget) return;

            var me = flight.context.Self.Kinematics.pos;
            var breaking = pilot.CurrentStance is TacticalStance.Withdraw
                or TacticalStance.JumpOut or TacticalStance.LastStand;
            var color = breaking ? BreakingLabel : StanceLabelColor;
            Ring(me, MarkRadius, color, 3f);
            Text(me + Vector2.up * (MarkRadius + 1f),
                StanceLabel(pilot.AuthoredTemper.name, pilot.CurrentStance, pilot.LastOutlook, pilot.StanceState),
                color, LabelFontSize);
        }

        internal static string StanceLabel(string temperName, TacticalStance stance, in FightOutlook outlook,
            in StanceMemory memory)
        {
            var stanceName = ObjectNames.NicifyVariableName(stance.ToString());
            var shown = ShownTemper(temperName);
            var head = shown == null ? stanceName : $"{shown} · {stanceName}";
            var line = head + "\noutlook " + outlook.score.ToString("0.00", CultureInfo.InvariantCulture);
            if (stance != TacticalStance.Withdraw) return line;
            return line + "\nwithdrawing " + OneDecimal(memory.stanceSeconds) + " s";
        }

        private static string ShownTemper(string temperName)
        {
            if (string.IsNullOrEmpty(temperName)) return null;
            const string suffix = "Temper";
            if (!temperName.EndsWith(suffix, StringComparison.Ordinal)) return temperName;
            var stem = temperName.Substring(0, temperName.Length - suffix.Length);
            return stem.Length == 0 ? temperName : stem;
        }

        private static string OneDecimal(float seconds) => seconds.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
