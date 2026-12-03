using Balance;
using UnityEngine;

namespace Substrate.Sessions
{
    /// <summary>
    /// One difficulty level's pacing, shared by every run sector that lands at that position.
    /// A sector with its own waves swaps in its own asset for that position.
    /// </summary>
    [CreateAssetMenu(fileName = "Pacing", menuName = "Game/Sector Pacing")]
    public sealed class SectorPacing : ScriptableObject
    {
        [Tooltip("The waves, caps, hunt, stations, elite and asteroid field preset a sector flies at this position. " +
                 "Every run sector referencing this asset for a position gets a copy of these values there.")]
        [Stat] public PacingBlock block = new();
    }
}
