using UnityEngine;

namespace Ships.Keystones.Kits
{
    [CreateAssetMenu(menuName = "Game/Ships/Ram Impact Feel")]
    public sealed class RamImpactFeel : ScriptableObject
    {
        [Tooltip("Real seconds the flight clock stops on a visible player ram hit. Zero disables the stop. Raise toward 1.5 for a longer contact beat before recoil.")]
        [Range(0f, 1.5f)] public float holdSeconds = .09f;

        [Tooltip("Fraction of Bulwark's remaining forward speed removed on a ship hit. Zero keeps the normal collision response, 0.8 removes 80%, and 1 stops its forward motion.")]
        [Range(0f, 1f)] public float forwardBrake;
    }
}
