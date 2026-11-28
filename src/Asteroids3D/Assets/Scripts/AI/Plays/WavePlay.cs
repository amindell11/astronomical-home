using AI.Formations;
using Movement;
using UnityEngine;

namespace AI.Plays
{
    /// <summary>
    /// A formation a wave's rival commands. It reads the player once, then commits to one of two answers.
    /// </summary>
    public abstract class WavePlay : ScriptableObject
    {
        [Tooltip("Seconds between the wave reading the player and committing to its answer.")]
        [Min(0f)] public float readDelay = 0.5f;

        [Tooltip("Seconds the wave takes to re-form between an answer and the next impose.")]
        [Min(0f)] public float reformSeconds = 2.5f;

        [Tooltip("Units between a searching wave's ships, astern of the rival.")]
        [Min(0f)] public float searchSpacing = 8f;

        [Tooltip("Fraction of the rival's top speed the formation's frame moves at.")]
        [Range(0.05f, 1f)] public float frameSpeed = 0.4f;

        [Tooltip("Degrees a second the formation's frame turns, at most.")]
        [Min(0f)] public float frameTurnRate = 15f;

        [Tooltip("Units from the target the formation's frame holds at.")]
        [Min(0f)] public float standoff = 22f;

        [Tooltip("How strongly a ship holds its slot in the formation.")]
        [Min(0f)] public float positionAuthority = 1f;

        [Tooltip("How tightly a ship moves with the formation. Higher stops it overshooting its slot.")]
        [Min(0f)] public float velocityMatchAuthority = 0.1f;

        [Tooltip("How strongly a ship keeps its nose on the target while in formation. Below the slot hold, it flies nose-first to a distant slot.")]
        [Min(0f)] public float facingAuthority = 0.3f;

        internal abstract float AnswerSeconds { get; }

        internal abstract PlayRead Read(in PlayView view, Formation frame, float now);

        internal abstract Vector2 LocalSlot(in PlayView view, int rank);

        internal abstract bool Engages(in PlayView view, int rank);

        internal abstract PlayOrder? RivalOrder(in PlayView view, float speed);

        internal PlayOrder SearchOrder(in Kinematics rival, in Kinematics self, int rank, float speed)
        {
            var point = rival.pos - rival.Forward * rank * searchSpacing;
            return new PlayOrder(Vector2.ClampMagnitude(rival.vel + (point - self.pos), speed), engages: false);
        }
    }
}
