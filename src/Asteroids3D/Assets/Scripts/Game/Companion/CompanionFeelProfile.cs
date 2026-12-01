using UnityEngine;

namespace Game.Companion
{
    /// <summary>
    /// The companion's named knobs: the nag budget and how long a line holds for its length and fades. The
    /// game reads the asset its host serializes; the preview host edits that same asset live and saves it
    /// explicitly.
    /// </summary>
    [CreateAssetMenu(fileName = "CompanionFeel", menuName = "Game/Companion Feel")]
    public sealed class CompanionFeelProfile : ScriptableObject
    {
        [Tooltip("Least seconds between two spoken lines. A must-say line slot skips the wait.")]
        [SerializeField, Min(0f)] private float minLineIntervalSeconds = 25f;

        [Tooltip("Seconds a line may wait to be shown, such as behind a hidden HUD, before it is dropped.")]
        [SerializeField, Min(0f)] private float staleSeconds = 3f;

        [Tooltip("Least seconds a line stays fully shown. A longer line holds until it can be read.")]
        [SerializeField, Min(0f)] private float holdSeconds = 4f;

        [Tooltip("Characters a player reads per second mid-fight. Sets how long a long line holds.")]
        [SerializeField, Min(1f)] private float readingCharactersPerSecond = 12f;

        [Tooltip("Seconds a line takes to fade out after its hold.")]
        [SerializeField, Min(0f)] private float fadeSeconds = .4f;

        [Tooltip("Chance that an opening line with a possible reply is followed by one.")]
        [SerializeField, Range(0f, 1f)] private float replyChance = .6f;

        [Tooltip("Chance that a wave after a sector's first gets a combat-start line.")]
        [SerializeField, Range(0f, 1f)] private float laterWaveLineChance = 1f / 3f;

        [Tooltip("Chance, from 0 to 1, that selecting an owned ship in the hangar speaks one of that ship's lines. Higher speaks on more selects; 0 never does.")]
        [SerializeField, Range(0f, 1f)] private float shipSelectLineChance = 0.4f;

        [Tooltip("Least seconds between two hangar ship-select lines. A select inside the gap stays silent. Higher spaces them further apart; 0 allows one on every eligible select.")]
        [SerializeField, Min(0f)] private float shipSelectLineGapSeconds = 10f;

        [Tooltip("Colour of the companion's name on the comm line.")]
        [SerializeField] private Color companionColor = new Color(.78f, .62f, 1f);

        [Tooltip("Colour of a station crew's name, and of an enemy's when the moment names no faction.")]
        [SerializeField] private Color neutralSpeakerColor = new Color(.75f, .75f, .75f);

        public float MinLineIntervalSeconds => minLineIntervalSeconds;
        public float StaleSeconds => staleSeconds;
        public float HoldFor(string line) => Mathf.Max(holdSeconds, line.Length / readingCharactersPerSecond);
        public float FadeSeconds => fadeSeconds;
        public float ReplyChance => replyChance;
        public float LaterWaveLineChance => laterWaveLineChance;
        public float ShipSelectLineChance => shipSelectLineChance;
        public float ShipSelectLineGapSeconds => shipSelectLineGapSeconds;
        public Color CompanionColor => companionColor;
        public Color NeutralSpeakerColor => neutralSpeakerColor;
    }
}
