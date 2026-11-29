using System;

namespace AI.Navigation.Flight
{
    public enum FlightControllerMode
    {
        Deterministic = 0,
        Mpc = 1,
    }

    public enum FlightControllerOverride
    {
        Auto = 0,
        Deterministic = 1,
        Mpc = 2,
    }

    /// <summary>
    /// Process-wide flight controller override for live preview and A/B testing. Null (Auto) lets each
    /// job choose its own controller via <see cref="AI.Strategy.NavObjective"/>.
    /// </summary>
    public static class FlightControllerPolicy
    {
        public static FlightControllerMode? Override { get; set; }

        public static FlightControllerOverride Selection
        {
            get => Override switch
            {
                FlightControllerMode.Deterministic => FlightControllerOverride.Deterministic,
                FlightControllerMode.Mpc => FlightControllerOverride.Mpc,
                _ => FlightControllerOverride.Auto,
            };
            set => Override = value switch
            {
                FlightControllerOverride.Deterministic => FlightControllerMode.Deterministic,
                FlightControllerOverride.Mpc => FlightControllerMode.Mpc,
                _ => null,
            };
        }

        public static FlightControllerMode Resolve(FlightControllerMode jobMode) => Override ?? jobMode;

        public static bool TryParseOverride(string value, out FlightControllerOverride selection)
        {
            if (string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "hybrid", StringComparison.OrdinalIgnoreCase))
            {
                selection = FlightControllerOverride.Auto;
                return true;
            }

            if (string.Equals(value, "deterministic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "new", StringComparison.OrdinalIgnoreCase))
            {
                selection = FlightControllerOverride.Deterministic;
                return true;
            }

            if (string.Equals(value, "mpc", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "old", StringComparison.OrdinalIgnoreCase))
            {
                selection = FlightControllerOverride.Mpc;
                return true;
            }

            selection = default;
            return false;
        }
    }
}
