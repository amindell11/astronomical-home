using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UI.Screens
{
    /// <summary>
    /// The settings' uGUI: the rows it was given and Back, keyed. It owns only its controls; the host
    /// owns each setting; the controls apply changes through the row callbacks.
    /// </summary>
    public sealed class SettingsScreen : MonoBehaviour
    {
        private readonly List<InputAction> actions = new();
        private SettingsRow[] rows = Array.Empty<SettingsRow>();
        private Slider[] rowSliders = Array.Empty<Slider>();
        private Button[] rowButtons = Array.Empty<Button>();
        private Text[] values = Array.Empty<Text>();
        private GameObject[] markers = Array.Empty<GameObject>();
        private Font font;

        public bool Closed { get; private set; }

        public int Selected { get; private set; }

        public static SettingsScreen Create(Transform parent, Font font, IReadOnlyList<SettingsRow> rows)
        {
            if (rows == null || CountInteractive(rows) == 0)
                throw new ArgumentException("At least one interactive row is required.", nameof(rows));

            var go = new GameObject("SettingsScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ScreenKit.Canvas(go, CountInteractive(rows) < rows.Count ? CanvasScaler.ScreenMatchMode.Expand
                : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight);
            var screen = go.AddComponent<SettingsScreen>();
            screen.font = font;
            screen.Build(rows);
            screen.BindKeys();
            return screen;
        }

        public void Close() => Closed = true;

        private void Activate()
        {
            if (!rows[Selected].IsButton) return;
            ActivateRow(Selected);
        }

        public void Step(int direction)
        {
            var slider = rowSliders[Selected];
            if (slider)
            {
                slider.value = Mathf.Clamp01(slider.value + direction * 0.1f);
                return;
            }

            rows[Selected].Step(direction);
            values[Selected].text = rows[Selected].ValueText;
        }

        private void ActivateRow(int index)
        {
            rows[index].Click();
            values[index].text = rows[index].ValueText;
            if (!rows[index].IsDone) return;
            values[index].color = ScreenKit.Muted;
            rowButtons[index].interactable = false;
        }

        public void Select(int row)
        {
            Selected = Mathf.Clamp(row, 0, rows.Length - 1);
            for (var i = 0; i < markers.Length; i++)
                markers[i].SetActive(i == Selected);
        }

        private void OnDestroy()
        {
            foreach (var action in actions) action.Dispose();
            actions.Clear();
        }

        private void Build(IReadOnlyList<SettingsRow> specs)
        {
            ScreenKit.Dim(transform);
            ScreenKit.Label(ScreenKit.Centered(transform, "Title", 1000f, 72f, 250f), "SETTINGS", 40,
                ScreenKit.Paint, font, TextAnchor.MiddleCenter);

            var interactiveCount = CountInteractive(specs);
            rows = new SettingsRow[interactiveCount];
            rowSliders = new Slider[interactiveCount];
            rowButtons = new Button[interactiveCount];
            values = new Text[interactiveCount];
            markers = new GameObject[interactiveCount];
            var cursorY = 180f;
            var lastRowY = 0f;
            var interactiveIndex = 0;
            var sectionIndex = 0;
            for (var i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec.IsSection)
                {
                    var headerY = interactiveIndex > 0 ? cursorY + 4f : cursorY;
                    var header = ScreenKit.Centered(transform, "Section" + sectionIndex, 420f, 22f, headerY);
                    ScreenKit.Label(ScreenKit.Box(header, "Label", 0, 0, 420, 22), spec.Label, 11, ScreenKit.Muted,
                        font, TextAnchor.MiddleLeft);
                    ScreenKit.Fill(ScreenKit.Box(header, "Divider", 0, 21, 420, 1), ScreenKit.Line);
                    cursorY = headerY - 38f;
                    sectionIndex++;
                    continue;
                }

                rows[interactiveIndex] = spec;
                var row = ScreenKit.Centered(transform, "Row" + interactiveIndex, 420f, 38f, cursorY);
                lastRowY = cursorY;
                cursorY -= 44f;
                ScreenKit.Fill(row, ScreenKit.Backing).raycastTarget = !string.IsNullOrEmpty(spec.Tooltip);
                var marker = ScreenKit.Box(row, "Marker", 0, 0, 2, 38);
                ScreenKit.Fill(marker, ScreenKit.Paint);
                marker.gameObject.SetActive(interactiveIndex == 0);
                markers[interactiveIndex] = marker.gameObject;
                var labelWidth = spec.IsSlider ? 110f : 220f;
                ScreenKit.Label(ScreenKit.Box(row, "Label", 14, 0, labelWidth, 38), spec.Label, 11, ScreenKit.Ink, font);

                var rowIndex = interactiveIndex;
                Text valueText;
                if (spec.IsSlider)
                {
                    valueText = ScreenKit.Label(ScreenKit.Box(row, "Value", 340, 0, 66, 38), spec.ValueText,
                        11, ScreenKit.Muted, font, TextAnchor.MiddleRight);
                    rowSliders[rowIndex] = BuildSlider(row, spec.SliderValue, value =>
                    {
                        spec.OnSlider(value);
                        valueText.text = spec.ValueText;
                    });
                }
                else
                {
                    var control = ScreenKit.Box(row, "Control", 130, 0, 276, 38);
                    var valueColor = spec.IsButton && !spec.IsDone ? ScreenKit.Ink : ScreenKit.Muted;
                    valueText = ScreenKit.Label(ScreenKit.Box(row, "Value", 130, 0, 276, 38), spec.ValueText,
                        11, valueColor, font, TextAnchor.MiddleRight);
                    rowButtons[rowIndex] = ScreenKit.Button(control, () => ActivateRow(rowIndex));
                    if (spec.IsDone) rowButtons[rowIndex].interactable = false;
                }

                if (!string.IsNullOrEmpty(spec.Tooltip)) BuildTooltip(row, spec.Tooltip);
                values[rowIndex] = valueText;
                interactiveIndex++;
            }
            var back = ScreenKit.Centered(transform, "Back", 216f, 38f, lastRowY - 38f - 30f);
            ScreenKit.Fill(back, ScreenKit.Backing);
            ScreenKit.Button(back, Close);
            ScreenKit.Frame(back);
            ScreenKit.Label(ScreenKit.Box(back, "Option", 14, 0, 140, 38), "BACK", 11, ScreenKit.Ink, font);
            ScreenKit.Label(ScreenKit.Box(back, "Key", 140, 0, 62, 38), "ESC", 11, ScreenKit.Muted, font,
                TextAnchor.MiddleRight);
        }

        private void BuildTooltip(RectTransform row, string description)
        {
            var tooltip = ScreenKit.Box(row, "Tooltip", 430, 0, 300, 38);
            ScreenKit.Fill(tooltip, ScreenKit.Backing);
            ScreenKit.Frame(tooltip);
            ScreenKit.Label(ScreenKit.Box(tooltip, "Text", 8, 0, 284, 38), description, 11, ScreenKit.Ink, font);
            tooltip.gameObject.SetActive(false);

            var hover = row.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => tooltip.gameObject.SetActive(true));
            hover.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => tooltip.gameObject.SetActive(false));
            hover.triggers.Add(exit);
        }

        private static Slider BuildSlider(RectTransform row, float value, Action<float> onChanged)
        {
            var rect = ScreenKit.Box(row, "Slider", 130, 0, 200, 38);
            var background = ScreenKit.Box(rect, "Background", 0, 18, 200, 2);
            ScreenKit.Fill(background, ScreenKit.Line);

            var fillArea = ScreenKit.Box(rect, "Fill Area", 0, 18, 200, 2);
            var fill = ScreenKit.Box(fillArea, "Fill", 0, 0, 200, 2);
            ScreenKit.Fill(fill, ScreenKit.Paint);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            var handleArea = ScreenKit.Box(rect, "Handle Slide Area", 0, 10, 200, 18);
            var handle = ScreenKit.Box(handleArea, "Handle", 0, 0, 10, 0);
            handle.pivot = new Vector2(.5f, .5f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = ScreenKit.Ink;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handleImage;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            // Slider skips a visual update when the value does not change.
            slider.SetValueWithoutNotify(value == 0f ? 1f : 0f);
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        private void BindKeys()
        {
            Listen("Back", "<Keyboard>/escape", Close, "<Gamepad>/buttonEast", "<Gamepad>/start");
            Listen("Up", "<Keyboard>/upArrow", () => Select(Selected - 1), "<Gamepad>/dpad/up");
            Listen("Down", "<Keyboard>/downArrow", () => Select(Selected + 1), "<Gamepad>/dpad/down");
            Listen("Left", "<Keyboard>/leftArrow", () => Step(-1), "<Gamepad>/dpad/left");
            Listen("Right", "<Keyboard>/rightArrow", () => Step(1), "<Gamepad>/dpad/right");
            Listen("Activate", "<Keyboard>/enter", Activate, "<Keyboard>/numpadEnter", "<Keyboard>/space",
                "<Gamepad>/buttonSouth");
        }

        private static int CountInteractive(IReadOnlyList<SettingsRow> rows)
        {
            var count = 0;
            for (var i = 0; i < rows.Count; i++)
                if (!rows[i].IsSection) count++;
            return count;
        }

        private void Listen(string name, string binding, Action onPerformed, params string[] more)
        {
            var action = new InputAction(name, InputActionType.Button, binding);
            foreach (var path in more) action.AddBinding(path);
            action.performed += _ => onPerformed();
            action.Enable();
            actions.Add(action);
        }
    }
}
