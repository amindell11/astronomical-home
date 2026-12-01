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
            GizmoView.Register(typeof(AIFlight), "play", "Wave play",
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

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected, typeof(AIFlight))]
        private static void Draw(AIFlight flight, GizmoType gizmoType)
        {
            if (!GizmoView.IsOn(typeof(AIFlight), "play") || !GizmoView.InScope(flight)) return;
            if (!Application.isPlaying) return;
            if (flight.context == null) return;
            var run = flight.context.Run;
            if (run == null || run.Broken) return;
            if (flight.context.Self.Id != run.Rival.Id) return;

            if (run.Idle)
            {
                Handles.Label(GamePlane.PlanePointToWorld(run.Rival.Kinematics.pos),
                    $"{run.Play.name} · no minions",
                    new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
                return;
            }

            if (!flight.context.Senses.HasTarget)
            {
                Handles.Label(GamePlane.PlanePointToWorld(run.Rival.Kinematics.pos),
                    $"{run.Play.name} · Searching",
                    new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
                return;
            }

            var now = Time.time;
            var rival = run.Rival.Kinematics;
            var target = flight.context.Senses.Target.Kinematics;
            var view = run.View(rival, target, now);
            var origin = run.Frame.ToWorld(Vector2.zero, now);
            const float cross = 1.5f;
            Handles.color = Hinge;
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin + Vector2.left * cross),
                GamePlane.PlanePointToWorld(origin + Vector2.right * cross), MarkThickness);
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin + Vector2.down * cross),
                GamePlane.PlanePointToWorld(origin + Vector2.up * cross), MarkThickness);
            var tip = run.Frame.ToWorld(new Vector2(0f, BearingLength), now);
            Handles.color = Bearing;
            Handles.DrawLine(GamePlane.PlanePointToWorld(origin), GamePlane.PlanePointToWorld(tip), MarkThickness);
            var dir = (tip - origin).normalized;
            var side = Vector2.Perpendicular(dir);
            var barb = tip - dir * 2.5f;
            Handles.DrawLine(GamePlane.PlanePointToWorld(tip), GamePlane.PlanePointToWorld(barb + side * 1.2f), MarkThickness);
            Handles.DrawLine(GamePlane.PlanePointToWorld(tip), GamePlane.PlanePointToWorld(barb - side * 1.2f), MarkThickness);

            // LocalSlot is skipped while searching or brawling free.
            var formed = view.stage != PlayStage.Searching && view.stage != PlayStage.Brawl;
            if (formed && view.minions > 0)
            {
                Handles.color = Wall;
                Handles.DrawLine(GamePlane.PlanePointToWorld(run.SlotPoint(0, rival, target, now)),
                    GamePlane.PlanePointToWorld(run.SlotPoint(view.minions, rival, target, now)), MarkThickness);
            }

            if (formed)
            {
                DrawSlot(run, run.Rival, 0, rival, target, now);
                var members = run.Members;
                for (var i = 0; i < members.Count; i++)
                {
                    var ship = members[i];
                    if (!ship || !ship.gameObject.activeInHierarchy) continue;
                    DrawSlot(run, ship, run.RankOf(ship), rival, target, now);
                }
            }

            var wall = run.Play as ShieldWall;
            if (wall && view.stage == PlayStage.Imposing)
            {
                Ring(run.SlotPoint(0, rival, target, now), wall.readRange, ReadRange, ThinThickness);
                Ring(run.SlotPoint(view.minions, rival, target, now), wall.readRange, ReadRange, ThinThickness);
            }

            var stageSeconds = view.stageSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var imposedSeconds = view.imposedSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            var mirror = view.mirror.ToString("+0;-0", CultureInfo.InvariantCulture);
            Handles.Label(GamePlane.PlanePointToWorld(origin + Vector2.up * (HingeRadius + 1f)),
                $"{run.Play.name} · {view.stage}\n" +
                $"stage {stageSeconds} s · imposed {imposedSeconds} s · read {view.read} · mirror {mirror} · minions {view.minions}",
                new GUIStyle { normal = { textColor = Readout }, fontSize = 12 });
        }

        private static void DrawSlot(PlayRun run, Ship ship, int rank, in Kinematics rival, in Kinematics target, float now)
        {
            var slot = run.SlotPoint(rank, rival, target, now);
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
