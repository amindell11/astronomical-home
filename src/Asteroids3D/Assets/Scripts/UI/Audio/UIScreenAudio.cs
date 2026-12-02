using System;
using FMODUnity;
using UnityEngine;

namespace UI.Audio
{
    public sealed class UIScreenAudio : MonoBehaviour
    {
        private const float WindowOpenMinGapSeconds = .05f;

        [Header("Menu UI (bus:/UI)")]
        [Tooltip("One-shot played when confirming a menu button on Title or Pause.")]
        [SerializeField] private EventReference confirmEvent;
        [Tooltip("One-shot played when leaving Settings or backing out of Title.")]
        [SerializeField] private EventReference backEvent;
        [Tooltip("One-shot played when the Pause menu opens and freezes world audio.")]
        [SerializeField] private EventReference pauseOpenEvent;
        [Tooltip("One-shot played when resuming flight from the Pause menu.")]
        [SerializeField] private EventReference pauseCloseEvent;
        [Tooltip("One-shot played when flipping a Settings toggle or cycling a Settings choice.")]
        [SerializeField] private EventReference toggleEvent;

        [Header("CRT Canopy Screens (bus:/UI/HUD)")]
        [Tooltip("One-shot played when a chamfered CRT screen window unfolds through the canopy.")]
        [SerializeField] private EventReference crtWindowOpenEvent;
        [Tooltip("One-shot played when a chamfered CRT screen window folds closed.")]
        [SerializeField] private EventReference crtWindowCloseEvent;
        [Tooltip("One-shot played when confirming or advancing a CRT screen (Recap, Pickers, Scoreboard, Feedback).")]
        [SerializeField] private EventReference crtConfirmEvent;
        [Tooltip("One-shot played when skipping or dismissing a CRT picker or feedback window.")]
        [SerializeField] private EventReference crtBackEvent;

        private float lastWindowOpenAt = float.NegativeInfinity;

        private void Awake()
        {
            if (confirmEvent.IsNull || backEvent.IsNull || pauseOpenEvent.IsNull || pauseCloseEvent.IsNull ||
                toggleEvent.IsNull || crtWindowOpenEvent.IsNull || crtWindowCloseEvent.IsNull ||
                crtConfirmEvent.IsNull || crtBackEvent.IsNull)
                throw new InvalidOperationException(
                    "UIScreenAudio needs all menu and CRT screen EventReferences assigned.");
        }

        public void PlayConfirm() => RuntimeManager.PlayOneShot(confirmEvent);
        public void PlayBack() => RuntimeManager.PlayOneShot(backEvent);
        public void PlayPauseOpen() => RuntimeManager.PlayOneShot(pauseOpenEvent);
        public void PlayPauseClose() => RuntimeManager.PlayOneShot(pauseCloseEvent);
        public void PlayToggle() => RuntimeManager.PlayOneShot(toggleEvent);

        public void PlayCrtWindowOpen()
        {
            var now = Time.unscaledTime;
            if (now - lastWindowOpenAt < WindowOpenMinGapSeconds) return;
            lastWindowOpenAt = now;
            RuntimeManager.PlayOneShot(crtWindowOpenEvent);
        }

        public void PlayCrtWindowClose() => RuntimeManager.PlayOneShot(crtWindowCloseEvent);
        public void PlayCrtConfirm() => RuntimeManager.PlayOneShot(crtConfirmEvent);
        public void PlayCrtBack() => RuntimeManager.PlayOneShot(crtBackEvent);
    }
}
