using System;
using AI.Formations;
using AI.Strategy;
using Ships.Registry;
using UnityEngine;

namespace AI.Plays
{
    /// <summary>
    /// A wave that only holds shapes, so formation flight can be judged.
    /// </summary>
    [CreateAssetMenu(fileName = "FormationDrill", menuName = "AI/Plays/Formation Drill")]
    public sealed class FormationDrill : WavePlay
    {
        [Tooltip("Units between ships on the line and between wedge rows.")]
        [Min(0f)] public float spacing = 8f;

        [Tooltip("Units from the rival to each ship on the ring.")]
        [Min(0f)] public float ringRadius = 12f;

        [Tooltip("Seconds each shape holds.")]
        [Min(0.05f)] public float shapeSeconds = 10f;

        internal override float AnswerSeconds => 0f;

        internal override bool CanShatter => false;

        internal override PlayRead Read(in PlayView view, Formation frame, float now) => PlayRead.None;

        internal override Vector2 LocalSlot(in PlayView view, int rank)
        {
            if (rank == 0) return Vector2.zero;
            var shape = Mathf.FloorToInt(view.imposedSeconds / shapeSeconds) % 3;
            switch (shape)
            {
                case 0:
                    return new Vector2(view.mirror * rank * spacing, 0f);
                case 1:
                {
                    var row = (rank + 1) / 2;
                    var side = rank % 2 == 1 ? 1 : -1;
                    return new Vector2(side * row * spacing, -row * spacing);
                }
                case 2:
                {
                    var theta = 2f * Mathf.PI * (rank - 1) / Mathf.Max(view.minions, 1);
                    return new Vector2(ringRadius * Mathf.Sin(theta), ringRadius * Mathf.Cos(theta));
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(view.imposedSeconds), shape, null);
            }
        }

        internal override bool Engages(in PlayView view, int rank) => false;

        internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed) => null;
    }
}
