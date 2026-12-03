using Game;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>Full-screen canvas <see cref="GameHost"/> shows over its non-interactive steps.</summary>
    [RequireComponent(typeof(Canvas))]
    public class LoadingSplash : MonoBehaviour
    {
        private Canvas canvas;
        private Graphic[] artwork;
        private Image curtain;

        public bool CoveringLaunch => curtain.enabled;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            artwork = GetComponentsInChildren<Graphic>(true);
            curtain = gameObject.AddComponent<Image>();
            curtain.color = Color.black;
            curtain.raycastTarget = false;
            curtain.enabled = false;
        }

        public void SetBlackout(float opacity)
        {
            if (!curtain.enabled)
            {
                foreach (var graphic in artwork) graphic.enabled = false;
                curtain.enabled = true;
            }
            curtain.color = new Color(0f, 0f, 0f, opacity);
            canvas.enabled = true;
        }

        public void SetVisible(bool visible)
        {
            canvas.enabled = visible;
            if (!curtain.enabled) return;
            curtain.enabled = false;
            foreach (var graphic in artwork) graphic.enabled = true;
        }
    }
}
