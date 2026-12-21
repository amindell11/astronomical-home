using UnityEngine;

namespace UI.Screens
{
    /// <summary>
    /// The host holds the clock and controls playtest feedback availability; the screen takes
    /// the player's choice.
    /// </summary>
    public sealed class PauseScreen : MonoBehaviour
    {
        public enum Option { Resume, Settings, QuitRun, LeaveFeedback, QuitToMainMenu }

        /// <summary>Null until answered; the first answer stands.</summary>
        public Option? Choice { get; private set; }

        public static PauseScreen Create(Transform parent, Font font, bool playtest = false, bool runActive = true,
            bool canQuit = true)
        {
            var go = new GameObject("PauseScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ScreenKit.Canvas(go);
            var screen = go.AddComponent<PauseScreen>();
            screen.Build(font, playtest, runActive, canQuit);
            return screen;
        }

        public void Choose(Option option) => Choice ??= option;

        private void Build(Font font, bool playtest, bool runActive, bool canQuit)
        {
            ScreenKit.Dim(transform);
            ScreenKit.Label(ScreenKit.Centered(transform, "Title", 1000f, 72f, 110f), "PAUSED", 40,
                ScreenKit.Paint, font, TextAnchor.MiddleCenter);
            var keys = gameObject.AddComponent<ScreenKeys>();
            void Offer(Option option, string caption, string key, float y, params string[] bindings)
            {
                ScreenKit.Option(transform, option.ToString(), caption, key, y, font, () => Choose(option));
                keys.Listen(option.ToString(), () => Choose(option), bindings);
            }

            Offer(Option.Resume, "RESUME", "ESC", 20f, "<Keyboard>/escape", "<Gamepad>/start", "<Gamepad>/buttonEast");
            Offer(Option.Settings, "SETTINGS", "S", -30f, "<Keyboard>/s", "<Gamepad>/buttonNorth");
            if (canQuit)
                Offer(runActive ? Option.QuitRun : Option.QuitToMainMenu, runActive ? "QUIT RUN" : "QUIT TO MAIN MENU",
                    "Q", playtest ? -130f : -80f, "<Keyboard>/q", "<Gamepad>/buttonWest");
            if (playtest)
                Offer(Option.LeaveFeedback, "LEAVE FEEDBACK", "F", -80f, "<Keyboard>/f", "<Gamepad>/buttonSouth");
        }
    }
}
