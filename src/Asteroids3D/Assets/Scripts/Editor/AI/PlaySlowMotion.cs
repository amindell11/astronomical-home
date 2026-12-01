using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AI
{
    /// <summary>
    /// [ halves and ] doubles time in editor play mode, \ restores it; for watching wave plays slowly.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlaySlowMotion
    {
        private const float Slowest = 0.125f;

        private static float scale = 1f;

        static PlaySlowMotion()
        {
            EditorApplication.update += OnUpdate;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
                scale = 1f;
        }

        private static void OnUpdate()
        {
            if (!EditorApplication.isPlaying || Keyboard.current == null) return;

            var keyboard = Keyboard.current;
            float next;
            if (keyboard.leftBracketKey.wasPressedThisFrame)
                next = Mathf.Max(Slowest, scale * 0.5f);
            else if (keyboard.rightBracketKey.wasPressedThisFrame)
                next = Mathf.Min(1f, scale * 2f);
            else if (keyboard.backslashKey.wasPressedThisFrame)
                next = 1f;
            else
                return;

            scale = next;
            Time.timeScale = scale;
            Debug.Log($"Play slow motion: {scale}x");
        }
    }
}
