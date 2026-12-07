using UnityEngine;

namespace AI.Jobs.Search
{
    /// <summary>The one concealment-search law every faction shares: how far the press leads the target's last velocity, how the sweep passes that point, and when the hunt gives up.</summary>
    [CreateAssetMenu(menuName = "AI/Search Settings", fileName = "SearchSettings")]
    public sealed class SearchSettings : ScriptableObject
    {
        [Tooltip("Seconds of the target's last observed velocity the press projects ahead. 0 searches the last-seen point itself. 0 to 4: raising it searches further along the heading, lowering it searches closer to where the target vanished.")]
        [Range(0f, 4f)] public float pressLeadSeconds = 1.5f;

        [Tooltip("Fraction of the ship's top speed the search flies at. 0.2 to 1: raising it closes and sweeps faster, lowering it searches more slowly.")]
        [Range(0.2f, 1f)] public float speedFraction = 0.8f;

        [Tooltip("Radius (units) of the sweep circle around the press point. The press ends when the ship comes this close. At least 2: raising it sweeps wider and ends the press sooner, lowering it presses closer and tightens the sweep.")]
        [Min(2f)] public float inspectionDistance = 8f;

        [Tooltip("Pass points spaced evenly on the sweep circle. The ship flies from one to the next, so more passes hug the circle and fewer cut closer across it. 2 to 8.")]
        [Range(2, 8)] public int sweepPasses = 3;

        [Tooltip("Distance (units) that counts as reaching a pass point. At least 1: raising it turns to the next pass sooner, lowering it demands a tighter arrival.")]
        [Min(1f)] public float passArrivalRadius = 5f;

        [Tooltip("Seconds of searching before the ship gives up, whatever phase it is in. At least 1: raising it hunts longer, lowering it gives up sooner.")]
        [Min(1f)] public float giveUpSeconds = 8f;
    }
}
