using UnityEngine;

namespace Game.Player
{
    [CreateAssetMenu(menuName = "Game/Ships/Ram Impact Feel")]
    public sealed class RamImpactFeel : ScriptableObject
    {
        [Tooltip("Real seconds the flight clock stops on a visible player ram hit. Zero disables the stop. Raise toward 1.5 for a longer contact beat before recoil.")]
        [Range(0f, 1.5f)] public float holdSeconds = .09f;
    }
}
