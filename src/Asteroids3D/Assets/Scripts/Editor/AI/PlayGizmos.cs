using System.Globalization;
using AI.Plays;
using Diagnostics;
using Movement;
using Ships;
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
                "the formation frame (a cross at its origin and its heading); each ship's slot, the rival's " +
                "included, and a line from the ship to it, red when it is farther than 4 units off; the read " +
                "range at the ends of a shield wall; the play, its stage and its clocks", "Combat");

        private const float HingeRadius = 2f;
        private const float SlotRadius = 1.2f;
        private const float BearingLength = 12f;
        private const float SlotSlack = 4f;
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
            if (commander.context == null) return;
            var call = commander.context.Call;
            if (call == null || call.Broken) return;
            if (commander.context.Self.Id != call.Rival.Id) return;

            if (call.Idle)
            {
                Handles.Label(GamePlane.PlanePointToWorld(call.Rival.Kinematics.pos),
                    $"{call.Play.name} · no minions",
                    new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
                return;
            }

            if (!commander.context.Combat.HasEnemy)
            {
                Handles.Label(GamePlane.PlanePointToWorld(call.Rival.Kinematics.pos),
                    $"{call.Play.name} · Searching",
                    new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
                return;
            }

            var now = Time.time;
            var rival = call.Rival.Kinematics;
            var target = commander.context.Combat.Enemy.Kinematics;
            var view = call.View(rival, target, now);
            var origin = call.Frame.ToWorld(Vector2.zero, now);
            const float cross = 1.5f;
            Handles.color = Hinge;
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin + Vector2.left * cross),
                GamePlane.PlanePointToWorld(origin + Vector2.right * cross), MarkThickness);
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin + Vector2.down * cross),
                GamePlane.PlanePointToWorld(origin + Vector2.up * cross), MarkThickness);
            var tip = call.Frame.ToWorld(new Vector2(0f, BearingLength), now);
            Handles.color = Bearing;
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin), GamePlane.PlanePointToWorld(tip), MarkThickness);
            var dir = (tip - origin).normalized;
            var side = Vector2.Perpendicular(dir);
            var barb = tip - dir * 2.5f;
            Handles.DrawLine(GamePlane.PlanePointToWorld(tip), GamePlane.PlanePointToWorld(barb + side * 1.2f), MarkThickness);
            Handles.DrawLine(GamePlane.PlanePointToWorld(tip), GamePlane.PlanePointToWorld(barb - side * 1.2f), MarkThickness);

            // LocalSlot throws while the wave is searching.
            var formed = view.stage != PlayStage.Searching;
            if (formed && view.minions > 0)
            {
                Handles.color = Wall;
                Handles.DrawLine(GamePlane.PlanePointToWorld(call.SlotPoint(0, rival, target, now)),
                    GamePlane.PlanePointToWorld(call.SlotPoint(view.minions, rival, target, now)), MarkThickness);
            }

            if (formed)
            {
                DrawSlot(call, call.Rival, 0, rival, target, now);
                var members = call.Members;
                for (var i = 0; i < members.Count; i++)
                {
                    var ship = members[i];
                    if (!ship || !ship.gameObject.activeInHierarchy) continue;
                    DrawSlot(call, ship, call.RankOf(ship), rival, target, now);
                }
            }

            var wall = call.Play as ShieldWall;
            if (wall && view.stage == PlayStage.Imposing)
            {
                Ring(call.SlotPoint(0, rival, target, now), wall.readRange, ReadRange, ThinThickness);
                Ring(call.SlotPoint(view.minions, rival, target, now), wall.readRange, ReadRange, ThinThickness);
            }

            var stageSeconds = view.stageSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var imposedSeconds = view.imposedSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var mirror = view.mirror.ToString("+0;-0", CultureInfo.InvariantCulture);
            Handles.Label(GamePlane.PlanePointToWorld(origin + Vector2.up * (HingeRadius + 1f)),
                $"{call.Play.name} · {view.stage}\n" +
                $"stage {stageSeconds} s · imposed {imposedSeconds} s · read {view.read} · mirror {mirror} · minions {view.minions}",
                new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
        }

        private static void DrawSlot(PlayCall call, Ship ship, int rank, in Kinematics rival, in Kinematics target, float now)
        {
            var slot = call.SlotPoint(rank, rival, target, now);
            var color = Vector2.Distance(ship.Kinematics.pos, slot) > SlotSlack ? OffSlot : OnSlot;
            Ring(slot, SlotRadius, color, MarkThickness);
            Handles.color = color;
            Handles.DrawLine(GamePlane.PlanePointToWorld(ship.Kinematics.pos), GamePlane.PlanePointToWorld(slot));
            Handles.Label(GamePlane.PlanePointToWorld(slot), rank.ToString(),
                new GUIStyle { normal = { textColor = color }, fontSize = 10 });
        }

        private static void Ring(Vector2 center, float radius, Color color, float thickness)
        {
            Handles.color = color;
            Handles.DrawWireDisc(GamePlane.PlanePointToWorld(center), PlaneNormal, radius, thickness);
        }
    }
}
