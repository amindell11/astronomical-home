using UnityEngine;

namespace Substrate.Sectors.Elements.SetDressing.Visual
{
    [CreateAssetMenu(fileName = "SetDressingMotionFeel", menuName = "Sectors/Set Dressing Motion Feel Profile")]
    public sealed class SetDressingMotionFeelProfile : ScriptableObject
    {
        [Tooltip("Farthest a floating prop wanders from where it was placed, in units. 0 holds it still; 0.1 to 0.5 reads as weightless. Larger starts to look like it is travelling.")]
        [Min(0f)] public float driftUnits = 0.3f;

        [Tooltip("Largest tilt about each axis while it floats, in degrees. 0 keeps the placed tilt; 3 to 8 is a slow tumble. Larger shows more of the prop's sides as it turns.")]
        [Min(0f)] public float driftDegrees = 6f;

        [Tooltip("Seconds over which the float changes course. 10 to 30 is calm; smaller is busier, larger is nearly still.")]
        [Min(.01f)] public float driftSeconds = 14f;

        [Tooltip("How far the free end of a rope, cable or flag swings, as a fraction of its length. 0 freezes loose parts; 0.05 to 0.15 is a lazy sway. Larger looks like wind.")]
        [Range(0f, .5f)] public float swayFraction = 0.1f;

        [Tooltip("Cap on that swing in units, so a long banner does not whip farther than a short one reads. 0.2 to 0.8 is typical.")]
        [Min(0f)] public float swayMaxUnits = 0.5f;

        [Tooltip("Seconds for one back-and-forth of a loose part. 3 to 8 is weightless; under 2 looks like wind or thrust.")]
        [Min(.01f)] public float swaySeconds = 5f;

        [Tooltip("How far the swing lags from the fixed end to the free end, in swings. 0 moves the whole part as one; 0.3 to 0.8 sends a wave down it, which is what makes cloth flutter.")]
        [Range(0f, 2f)] public float swayLag = 0.55f;
    }
}
