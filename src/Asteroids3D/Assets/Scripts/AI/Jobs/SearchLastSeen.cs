using AI.Strategy;
using Ships.Registry;

namespace AI.Jobs
{
    /// <summary>A target that concealed itself is hunted where it was last seen, guns cold, until it shows or dies.</summary>
    internal static class SearchLastSeen
    {
        internal static BrainDecision Fly(ShipId target) => new(NavObjective.LastSeen(target), keystone: KeystoneUse.Hold);
    }
}
