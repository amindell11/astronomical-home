using System.Collections.Generic;
using UI.Screens.Windows;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UI.Screens
{
    /// <summary>
    /// The playtest note box used during pause and after a run. The player answers through
    /// <see cref="Note"/>; the host writes it with the appropriate run context.
    /// </summary>
    public sealed class RunFeedbackScreen : MonoBehaviour
    {
        private const string DefeatPrompt = "WHAT KILLED YOU? WHAT FELT OFF?";
        private const string VictoryPrompt = "HOW DID THE RUN FEEL? WHAT FELT OFF?";

        public const int MaxLength = 500;

        private const float Width = 640f;
        private const float Height = 286f;
        private const float Inset = 20f;

        private readonly List<InputAction> actions = new();
        private ScreenFonts fonts;
        private ScreenLayers layers;
        private ScreenWindow window;
        private InputField field;
        private bool focused;

        /// <summary>Null until answered; empty when skipped or saved blank. The first answer stands.</summary>
        public string Note { get; private set; }

        public bool Saved { get; private set; }

        public static RunFeedbackScreen Create(Transform parent, ScreenCameras cameras, bool victory) =>
            Create(parent, cameras, victory ? VictoryPrompt : DefeatPrompt);

        public static RunFeedbackScreen CreateForPause(Transform parent, ScreenCameras cameras) =>
            Create(parent, cameras, "HOW IS THE RUN FEELING? WHAT FEELS OFF?");

        public static RunFeedbackScreen CreateForHangar(Transform parent) =>
            Create(parent, null, "HOW IS THE HANGAR FEELING? WHAT FEELS OFF?");

        private static RunFeedbackScreen Create(Transform parent, ScreenCameras cameras, string prompt)
        {
            var go = new GameObject("RunFeedbackScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var layers = ScreenLayers.Create(go, cameras);
            var screen = go.AddComponent<RunFeedbackScreen>();
            screen.layers = layers;
            screen.Build(prompt);
            screen.BindKeys();
            return screen;
        }

        public void Save()
        {
            if (Note != null) return;
            Saved = true;
            Note = field.text.Trim();
        }

        public void Skip() => Note ??= string.Empty;

        private void Awake() => fonts = ScreenFonts.Load();

        // Focus waits for the opening keystroke to clear.
        private void Update()
        {
            if (focused || window.Open < 1f) return;
            focused = true;
            field.ActivateInputField();
        }

        private void OnDestroy()
        {
            foreach (var action in actions) action.Dispose();
            actions.Clear();
        }

        private void Build(string prompt)
        {
            WindowKit.Fade(layers.Under, WindowKit.StrongFade);
            var panel = ScreenKit.Centered(transform, "Panel", Width, Height + 58f, 0f);
            window = ScreenWindow.Create(panel, layers, "Feedback", 0f, 0f, Width, Height, "PLAYTEST FEEDBACK",
                fonts.Label);
            var body = window.Body;
            var width = Width - 2f * Inset;
            WindowKit.Label(body, "Prompt", prompt, Inset, 14f, width, 22f, 16, WindowKit.Ink, fonts.Label);
            BuildField(body, Inset, 46f, width, Height - ScreenWindow.BarHeight - 46f - Inset);
            WindowKit.KeyButton(layers, ScreenKit.Box(panel, "Skip", 0f, Height + 17f, 200f, 41f), "SKIP", "ESC",
                fonts.Label, Skip);
            WindowKit.KeyButton(layers, ScreenKit.Box(panel, "Save", Width - 260f, Height + 17f, 260f, 41f),
                "SAVE NOTE", "ENTER ›", fonts.Label, Save);
            window.Play();
        }

        private void BuildField(RectTransform body, float x, float y, float width, float height)
        {
            var box = ScreenKit.Box(body, "Field", x, y, width, height);
            var back = box.gameObject.AddComponent<Image>();
            back.color = WindowKit.Lit(layers, ScreenKit.Hover);
            WindowKit.Shape(ScreenKit.Box(box, "Frame", 0f, 0f, width, height), WindowKit.Line, 0f, 1.5f);
            var placeholder = Area(box, "Placeholder", width, height, WindowKit.Dim);
            placeholder.text = "Type a note, or press Esc to skip";
            var text = Area(box, "Text", width, height, WindowKit.Ink);
            field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = back;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = MaxLength;
            field.lineType = InputField.LineType.MultiLineSubmit;
            field.caretColor = WindowKit.Ink;
            field.customCaretColor = true;
            field.selectionColor = WindowKit.Lit(layers, new Color(1f, 1f, 1f, .3f));
            field.transition = Selectable.Transition.None;
        }

        private Text Area(RectTransform box, string name, float width, float height, Color color)
        {
            const float pad = 12f;
            var text = ScreenKit.Label(ScreenKit.Box(box, name, pad, pad, width - 2f * pad, height - 2f * pad), "",
                17, color, fonts.Label, TextAnchor.UpperLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private void BindKeys()
        {
            Listen("Save", Save, "<Keyboard>/enter", "<Keyboard>/numpadEnter");
            Listen("Skip", Skip, "<Keyboard>/escape", "<Gamepad>/buttonEast");
        }

        private void Listen(string name, System.Action onPerformed, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button, bindings[0]);
            for (var i = 1; i < bindings.Length; i++) action.AddBinding(bindings[i]);
            action.performed += _ => onPerformed();
            action.Enable();
            actions.Add(action);
        }
    }
}
