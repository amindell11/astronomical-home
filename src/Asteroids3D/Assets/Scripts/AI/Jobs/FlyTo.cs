using AI.Strategy;
using UnityEngine;

namespace AI.Jobs
{
    /// <summary>An owner's route: straight at a point, guns cold.</summary>
    internal static class FlyTo
    {
        internal static BrainDecision Fly(Vector2 self, Vector2 point, float speed) =>
            new(NavObjective.Planar((point - self).normalized * speed));
    }
}
