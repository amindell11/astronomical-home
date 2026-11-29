using AI.Formations;
using AI.Strategy;
using Ships.Registry;
using UnityEngine;

namespace AI.Plays
{
    /// <summary>
    /// A formation a wave flies around its rival. It reads the player once, then commits to one of two answers.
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

        [Tooltip("Minimum alive minions needed to fly this play; below this count the wave fights free on MPC.")]
        [Min(1)] public int minMinions = 1;

        [Tooltip("Seconds the wave brawls free on MPC after its formation shatters before rallying into a new play.")]
        [Min(0.5f)] public float brawlSeconds = 5f;

        [Tooltip("Slot error in units past which a minion counts as scattered for the formation shatter check.")]
        [Min(1f)] public float shatterDistance = 14f;

        [Tooltip("When on, minions hold their formation slot even when hurt; when off, a focused minion peels off via its wounded tactic and rejoins once recovered.")]
        public bool holdsThroughWound = true;

        internal virtual bool CanShatter => true;

        internal virtual bool BrawlAfter(PlayRead read) => false;

        internal abstract float AnswerSeconds { get; }

        internal abstract PlayRead Read(in PlayView view, Formation frame, float now);

        internal abstract Vector2 LocalSlot(in PlayView view, int rank);

        internal abstract bool Engages(in PlayView view, int rank);

        internal abstract BrainDecision? RivalJob(in PlayView view, ShipId target, float speed);
    }
}
