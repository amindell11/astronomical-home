using AI.Formations;
using AI.Strategy;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class HoldStation
    {
        internal static BrainDecision Fly(ShipId target, FormationStation station, float positionAuthority,
            float velocityAuthority, float facingAuthority, bool engages)
        {
            var nav = NavObjective.Anchored(target)
                .Station(station, positionAuthority, velocityAuthority)
                .Facing(0f, facingAuthority);
            return new BrainDecision(nav, engages, engages);
        }
    }
}
