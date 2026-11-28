using System.Globalization;
using AI.Plays;
using Diagnostics;
using Substrate;
using UnityEditor;
using UnityEngine;

namespace AI
{
    [InitializeOnLoad]
    internal static class PlayGizmos
    {
        static PlayGizmos() =>
            GizmoView.Register(typeof(AICommander), "play", "Wave play",
                "the rival's hinge and the bearing the wave formed on; each ship's slot (ring) and a line from " +
                "the ship to it, red when it is farther than 4 units off; the read range at the ends; the play, " +
                "its stage and its clocks", "Combat");

        private const float HingeRadius = 2f;
        private const float SlotRadius = 1.2f;
        private const float BearingLength = 12f;
        private const float SlotSlack = 4f;
        private const float DottedScreenSize = 4f;
        private const float MarkThickness = 2f;
        private const float ThinThickness = 1f;

        private static readonly Color Hinge = Color.white;
        private static readonly Color Bearing = Color.cyan;
        private static readonly Color Wall = Color.yellow;
        private static readonly Color OnSlot = Color.green;
        private static readonly Color OffSlot = Color.red;
        private static readonly Color ReadRange = Color.magenta;
        private static readonly Color Readout = Color.white;
        private static readonly Vector3 PlaneNormal = GamePlane.Rotation * Vector3.forward;

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AICommander))]
        private static void Draw(AICommander commander, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AICommander), "play") || !GizmoView.InScope(commander)) return;
            if (!Application.isPlaying) return;
            var call = commander.context?.Call;
            if (call == null || call.Broken) return;
            if (commander.context.Self.Id != call.Rival.Id) return;

            if (!commander.context.Combat.HasEnemy)
            {
                Handles.Label(GamePlane.PlanePointToWorld(call.Rival.Kinematics.pos),
                    $"{call.Play.name} · Searching",
                    new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
                return;
            }

            var view = call.View(call.Rival.Kinematics, commander.context.Combat.Enemy.Kinematics, Time.time);
            var hinge = view.rival.pos;
            Ring(hinge, HingeRadius, Hinge, MarkThickness);
            Handles.color = Bearing;
            Handles.DrawDottedLine(GamePlane.PlanePointToWorld(hinge),
                GamePlane.PlanePointToWorld(hinge + view.bearing * BearingLength), DottedScreenSize);

            // Slot throws while the wave is searching.
            var formed = view.stage != PlayStage.Searching;
            if (formed && view.minions > 0)
            {
                Handles.color = Wall;
                Handles.DrawLine(GamePlane.PlanePointToWorld(hinge),
                    GamePlane.PlanePointToWorld(call.Play.Slot(view, view.minions)), MarkThickness);
            }

            if (formed)
            {
                var members = call.Members;
                for (var i = 0; i < members.Count; i++)
                {
                    var ship = members[i];
                    if (!ship || !ship.gameObject.activeInHierarchy) continue;
                    var rank = call.RankOf(ship);
                    var slot = call.Play.Slot(view, rank);
                    var color = Vector2.Distance(ship.Kinematics.pos, slot) > SlotSlack ? OffSlot : OnSlot;
                    Ring(slot, SlotRadius, color, MarkThickness);
                    Handles.color = color;
                    Handles.DrawLine(GamePlane.PlanePointToWorld(ship.Kinematics.pos),
                        GamePlane.PlanePointToWorld(slot));
                    Handles.Label(GamePlane.PlanePointToWorld(slot), rank.ToString(),
                        new GUIStyle { normal = { textColor = color }, fontSize = 10 });
                }
            }

            if (call.Play is ShieldWall wall && view.stage == PlayStage.Imposing)
            {
                Ring(hinge, wall.readRange, ReadRange, ThinThickness);
                Ring(call.Play.Slot(view, view.minions), wall.readRange, ReadRange, ThinThickness);
            }

            var stageSeconds = view.stageSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var imposedSeconds = view.imposedSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var mirror = view.mirror.ToString("+0;-0", CultureInfo.InvariantCulture);
            Handles.Label(GamePlane.PlanePointToWorld(hinge + Vector2.up * (HingeRadius + 1f)),
                $"{call.Play.name} · {view.stage}\n" +
                $"stage {stageSeconds} s · imposed {imposedSeconds} s · read {view.read} · mirror {mirror} · minions {view.minions}",
                new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
        }

        private static void Ring(Vector2 center, float radius, Color color, float thickness)
        {
            Handles.color = color;
            Handles.DrawWireDisc(GamePlane.PlanePointToWorld(center), PlaneNormal, radius, thickness);
        }
    }
}
