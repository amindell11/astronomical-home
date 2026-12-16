using UnityEngine;

namespace UI.Screens
{
    /// <summary>
    /// The title's uGUI: the game's name with Play, Settings, Export runs and Quit, clickable and
    /// keyed, answered through <see cref="Choice"/>. The host shows it over the hangar sky and acts
    /// on the answer. When the host has an export result, one line of it sits under the options.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string GameName = "Andromeda";

        public enum Option { Play, Settings, Export, Quit }

        /// <summary>Null until answered; the first answer stands.</summary>
        public Option? Choice { get; private set; }

        public static TitleScreen Create(Transform parent, Font titleFont, Font labelFont, string exportResult = null)
        {
            var go = new GameObject("TitleScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ScreenKit.Canvas(go);
            var screen = go.AddComponent<TitleScreen>();
            screen.Build(titleFont, labelFont, exportResult);
            return screen;
        }

        public void Choose(Option option) => Choice ??= option;

        private void Build(Font titleFont, Font labelFont, string exportResult)
        {
            ScreenKit.Label(ScreenKit.Centered(transform, "Title", 1000f, 72f, 120f), GameName.ToUpperInvariant(), 56,
                ScreenKit.Paint, titleFont, TextAnchor.MiddleCenter);
            var keys = gameObject.AddComponent<ScreenKeys>();
            void Offer(Option option, string caption, string key, float y, params string[] bindings)
            {
                ScreenKit.Option(transform, option.ToString(), caption, key, y, labelFont, () => Choose(option));
                keys.Listen(option.ToString(), () => Choose(option), bindings);
            }

            Offer(Option.Play, "PLAY", "ENTER", -20f, "<Keyboard>/enter", "<Keyboard>/space", "<Gamepad>/buttonSouth",
                "<Gamepad>/start");
            Offer(Option.Settings, "SETTINGS", "S", -70f, "<Keyboard>/s", "<Gamepad>/buttonNorth");
            Offer(Option.Export, "EXPORT RUNS", "E", -120f, "<Keyboard>/e");
            Offer(Option.Quit, "QUIT", "ESC", -170f, "<Keyboard>/escape", "<Gamepad>/buttonEast");
            if (!string.IsNullOrEmpty(exportResult))
                ScreenKit.Label(ScreenKit.Centered(transform, "ExportResult", 720f, 24f, -224f), exportResult, 11,
                    ScreenKit.Ink, labelFont, TextAnchor.MiddleCenter);
        }
    }
}
