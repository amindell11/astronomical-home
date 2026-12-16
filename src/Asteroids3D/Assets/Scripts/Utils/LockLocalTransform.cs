using UnityEngine;

namespace Utils
{
    /// <summary>Holds a child, such as a pilot module, at a fixed local pose whatever edits it gets.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class LockLocalTransform : MonoBehaviour
    {
        [Tooltip("Desired local position that will be enforced each frame and when edited.")]
        public Vector3 lockedLocalPosition = Vector3.zero;

        [Tooltip("When true, local rotation will be forced to identity (0,0,0).")]
        public bool lockRotation = true;

        [Tooltip("When true, local scale will be forced to (1,1,1).")]
        public bool lockScale = true;

        private void OnEnable() => ApplyLock();

#if UNITY_EDITOR
        private void OnValidate() => ApplyLock();
#endif

        private void LateUpdate() => ApplyLock();

        private void ApplyLock()
        {
            transform.localPosition = lockedLocalPosition;
            if (lockRotation) transform.localRotation = Quaternion.identity;
            if (lockScale) transform.localScale = Vector3.one;
        }
    }
} 