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

        [Tooltip("How fast forward velocity bends toward the ship's nose while holding forward thrust with flight assist on and no manual strafe, in 1/s. Sensible range is 0 to 8. 0 disables carving. Raising it tracks the nose tighter through curves; lowering it lets the ship slide wider into drifts.")]
        [Min(0f)] public float carveGrip = 3.5f;

        [Tooltip("Maximum carving acceleration the ship can pull while bending momentum into a turn, in units per second squared. Sensible range is 0 to 60. 0 disables carving. Raising it tightens the minimum turning radius at high speed; lowering it makes fast or sharp turns break traction into a wider drift.")]
        [Min(0f)] public float maxCarveAccel = 35f;
    }
}
