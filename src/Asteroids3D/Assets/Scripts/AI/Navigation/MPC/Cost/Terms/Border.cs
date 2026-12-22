using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Solver-owned: the arena edge is ship character from MpcSettings, armed only when the decision carries a border.
    public static partial class Cost
    {
        /// <summary>Uncapped past the edge, so a ship already outside is still drawn back in. Rides the terminal ramp.</summary>
        internal static float BorderCost(State s, in CostInput input, in Config cfg)
        {
            if (cfg.wBorder <= 0f || input.border.active == 0) return 0f;
            var distance = math.distance(s.pos, input.border.center);
            var inner = input.border.radius - cfg.borderMargin;
            if (distance <= inner) return 0f;
            var depth = (distance - inner) / cfg.borderMargin;
            return cfg.wBorder * depth * depth;
        }
    }
}
