using System;
using Game.Player;
using UI;
using UI.Prompts;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Teaches the primary reload key. Runs in every sector, owned and ticked by the host.
    /// Whether it runs arrives from outside; a press leaves through the callback.
    /// This type never touches player prefs.
    /// </summary>
    internal sealed class ReloadLesson
    {
        private readonly Overlay overlay;
        private readonly Action<TutorialLessons> learn;
        private FirstRunPrompt chip;
        private bool learned;

        public ReloadLesson(Overlay overlay, Action<TutorialLessons> learn)
        {
            this.overlay = overlay;
            this.learn = learn;
        }

        public void Tick()
        {
            if (learned) return;
            if (chip)
            {
                if (overlay.Used(KeyHint.Reload))
                {
                    learned = true;
                    learn(TutorialLessons.ReloadHint);
                }
                return;
            }
            if (overlay.HintShowing || !overlay.Offers(KeyHint.Reload)) return;
            chip = overlay.ShowHint(KeyHint.Reload, () => !overlay.Offers(KeyHint.Reload));
        }

        public void End()
        {
            if (chip) UnityEngine.Object.Destroy(chip.gameObject);
        }
    }
}
