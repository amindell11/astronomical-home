using AI.Strategy;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    /// <summary>
    /// The one instruction a planar job hands its pilot: a world-plane velocity against the target, with the
    /// nose held on it while the guns are engaged. The pilot's reflexes bend the velocity and weaken the nose.
    /// </summary>
    internal static class JobDecision
    {
        internal static BrainDecision Planar(ShipId target, Vector2 velocity, bool engages, KeystoneUse keystone = KeystoneUse.OnSight,
            bool jump = false, bool? engagesOrdnance = null)
        {
            var nav = NavObjective.Anchored(target).Planar(velocity);
            if (engages) nav = nav.Facing(0f, 1f);
            return new BrainDecision(nav, engages, engagesOrdnance ?? engages, keystone, jump);
        }
    }
}
