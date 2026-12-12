using UnityEngine;

namespace Game.Player
{
    [CreateAssetMenu(fileName = "FlightAssist", menuName = "Game/Flight Assist Profile")]
    public sealed class FlightAssistProfile : ScriptableObject
    {
        [Tooltip("Share of the engines' authority the assist spends braking drift on a released axis.")]
        [Range(0f, 1f)] public float strength = 1f;

        [Tooltip("Drift speed along an axis, in units per second, at or above which the assist brakes with full strength. Below it the braking eases off linearly.")]
        [Min(0.01f)] public float fullBrakeSpeed = 8f;

        [Tooltip("Seconds after a key on an axis is released, or after a boost, before the assist brakes that axis.")]
        [Min(0f)] public float delay = 0.2f;

        [Tooltip("Keeps the player's maximum lateral force at all speeds and enables the lateral thrust multiplier, including with flight assist off. Turn off to restore the reduction in lateral force as speed rises.")]
        public bool fullLateralThrust = true;

        [Tooltip("Factor on the player's maximum lateral force while Full Lateral Thrust is enabled. Use 1 for stock maximum force. A value of 3 triples the force available for manual strafe, drift braking and coordinated turns.")]
        [Min(1f)] public float lateralThrustMultiplier = 1f;

        [Tooltip("Share of the sideways acceleration needed to carry forward velocity through a turn, from 0 to 1. Applies while holding forward thrust with flight assist active and no strafe input. Raise it for less sideways drift in turns, or set it to 0 for drift braking alone.")]
        [Range(0f, 1f)] public float turnCoordination = 0.5f;
    }
}
