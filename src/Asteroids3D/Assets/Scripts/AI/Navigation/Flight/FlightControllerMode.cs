using System;

namespace AI.Navigation.Flight
{
    public enum FlightControllerMode
    {
        Deterministic = 0,
        Mpc = 1,
    }

    /// <summary>
    /// Process-wide flight controller selection for live A/B comparison between the deterministic
    /// controller and the legacy MPC solver. Per-navigator overrides take precedence in tests.
    /// </summary>
    public static class FlightControllerPolicy
    {
        public static FlightControllerMode ActiveMode { get; set; } = FlightControllerMode.Deterministic;

        public static string ActiveLabel =>
            ActiveMode == FlightControllerMode.Deterministic ? "deterministic" : "mpc";

        public static bool TryParse(string value, out FlightControllerMode mode)
        {
            if (string.Equals(value, "deterministic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "new", StringComparison.OrdinalIgnoreCase))
            {
                mode = FlightControllerMode.Deterministic;
                return true;
            }

            if (string.Equals(value, "mpc", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "old", StringComparison.OrdinalIgnoreCase))
            {
                mode = FlightControllerMode.Mpc;
                return true;
            }

            mode = default;
            return false;
        }
    }
}
