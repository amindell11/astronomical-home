using System;
using AI.Formations;
using AI.Jobs;
using AI.Strategy;
using Ships.Registry;
using UnityEngine;

namespace AI.Plays
{
    [CreateAssetMenu(fileName = "ShieldWall", menuName = "AI/Plays/Shield Wall")]
    public sealed class ShieldWall : WavePlay
    {
        [Tooltip("Units between ships on the wall.")]
        [Min(0f)] public float spacing = 8f;

        [Tooltip("Degrees a second the wall swings toward the target while the wave imposes.")]
        [Min(0f)] public float swingRate = 20f;

        [Tooltip("Degrees the wall swings toward the target while the wave imposes, at most.")]
        [Min(0f)] public float maxSwing = 50f;

        [Tooltip("Degrees a second the door swings shut when the target goes for the free end.")]
        [Min(0f)] public float slamRate = 70f;

        [Tooltip("Degrees the door swings shut, at most.")]
        [Min(0f)] public float maxSlam = 110f;

        [Tooltip("Units from either end of the wall at which it reads which end the target goes for.")]
        [Min(0f)] public float readRange = 14f;

        [Tooltip("Seconds the answer holds before the wall re-forms.")]
        [Min(0f)] public float answerSeconds = 3f;

        [Tooltip("Seconds each ship's turn to fire lasts.")]
        [Min(0.05f)] public float rippleSlot = 0.4f;

        internal override float AnswerSeconds => answerSeconds;

        internal override PlayRead Read(in PlayView view, Formation frame, float now)
        {
            if (view.minions == 0) return PlayRead.None;
            var free = frame.ToWorld(LocalSlot(view, view.minions), now);
            var hinge = frame.ToWorld(Vector2.zero, now);
            var atFree = Vector2.Distance(view.target.pos, free);
            var atHinge = Vector2.Distance(view.target.pos, hinge);
            if (atFree > readRange && atHinge > readRange) return PlayRead.None;
            return atFree < atHinge ? PlayRead.A : PlayRead.B;
        }

        internal override Vector2 LocalSlot(in PlayView view, int rank)
        {
            if (rank == 0) return Vector2.zero;
            var radians = Angle(view) * Mathf.Deg2Rad;
            return new Vector2(view.mirror * Mathf.Cos(radians), Mathf.Sin(radians)) * (rank * spacing);
        }

        internal override bool Engages(in PlayView view, int rank)
        {
            if (rank == 0) return true;
            switch (view.stage)
            {
                case PlayStage.Reforming:
                case PlayStage.Searching:
                case PlayStage.Brawl:
                    return false;
                case PlayStage.AnswerA:
                case PlayStage.AnswerB:
                    return true;
                case PlayStage.Imposing:
                case PlayStage.Committing:
                    return Mathf.FloorToInt(view.imposedSeconds / rippleSlot) % Mathf.Max(view.minions, 1) == rank - 1;
                default:
                    throw new ArgumentOutOfRangeException(nameof(view.stage), view.stage, null);
            }
        }

        internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed)
        {
            if (view.stage != PlayStage.AnswerB) return null;
            return Charge.Fly(target, view.rival, view.target, 0f, speed);
        }

        private float Angle(in PlayView view)
        {
            var outerRadius = spacing * Mathf.Max(1, view.minions);
            var speedBudget = 4f / Mathf.Max(outerRadius, 0.01f) * Mathf.Rad2Deg;
            var swung = Mathf.Min(maxSwing, Mathf.Min(swingRate, speedBudget) * view.imposedSeconds);
            float Shut(float seconds) => Mathf.Min(maxSlam, swung + slamRate * seconds);
            switch (view.stage)
            {
                case PlayStage.Imposing:
                case PlayStage.Committing:
                    return swung;
                case PlayStage.AnswerA:
                    return Shut(view.stageSeconds);
                case PlayStage.AnswerB:
                    return swung;
                case PlayStage.Brawl:
                    return 0f;
                case PlayStage.Reforming:
                    if (view.read != PlayRead.A && view.read != PlayRead.B)
                        throw new InvalidOperationException("A re-forming wall has no answer to come back from.");
                    var from = view.read == PlayRead.A ? Shut(view.answerSeconds) : swung;
                    if (view.stageSeconds >= reformSeconds) return 0f;
                    return Mathf.Lerp(from, 0f, view.stageSeconds / reformSeconds);
                default:
                    throw new ArgumentOutOfRangeException(nameof(view.stage), view.stage, null);
            }
        }
    }
}
