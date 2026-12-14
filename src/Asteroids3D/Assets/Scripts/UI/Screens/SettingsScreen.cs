using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UI.Screens
{
    /// <summary>
    /// A titled uGUI list of the rows it was given, plus a pinned Back, keyed. Rows scroll in a viewport
    /// when they outgrow it. It owns only its controls; the host owns each setting; the controls apply
    /// changes through the row callbacks.
    /// </summary>
    public sealed class SettingsScreen : MonoBehaviour
    {
        private readonly List<InputAction> actions = new();
        private SettingsRow[] rows = Array.Empty<SettingsRow>();
        private Slider[] rowSliders = Array.Empty<Slider>();
        private Button[] rowButtons = Array.Empty<Button>();
        private Text[] values = Array.Empty<Text>();
        private GameObject[] markers = Array.Empty<GameObject>();
        private float[] rowCenter = Array.Empty<float>();
        private RectTransform viewport;
        private RectTransform content;
        private ScrollRect scroll;
        private float viewTop;
        private float viewBottom;
        private float restContentY;
        private Font font;

        private const float TitleCenter = 250f;
        private const float TitleHeight = 72f;
        private const float TitleBottom = TitleCenter - TitleHeight * 0.5f;
        private const float TitleTop = TitleCenter + TitleHeight * 0.5f;
        private const float BackHeight = 38f;
        private const float CanvasHalfHeight = 360f;
        private const float PinnedBackY = -CanvasHalfHeight + (CanvasHalfHeight - TitleTop) + BackHeight * 0.5f;
        private const float ViewportWidth = 1100f;
        private const float RowWidth = 420f;
        private const float RowHeight = 38f;

        public bool Closed { get; private set; }

        public int Selected { get; private set; }

        public static SettingsScreen Create(Transform parent, Font font, string title, IReadOnlyList<SettingsRow> rows)
        {
            if (rows == null || CountInteractive(rows) == 0)
                throw new ArgumentException("At least one interactive row is required.", nameof(rows));

            var go = new GameObject("SettingsScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ScreenKit.Canvas(go, CountInteractive(rows) < rows.Count ? CanvasScaler.ScreenMatchMode.Expand
                : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight);
            var screen = go.AddComponent<SettingsScreen>();
            screen.font = font;
            screen.Build(title, rows);
            screen.BindKeys();
            return screen;
        }

        public void Close() => Closed = true;

        private void Activate()
        {
            if (!rows[Selected].IsAction) return;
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
            Reveal(Selected);
        }

        private void OnDestroy()
        {
            foreach (var action in actions) action.Dispose();
            actions.Clear();
        }

        private void Reveal(int index)
        {
            if (!scroll.vertical) return;
            var half = RowHeight * 0.5f;
            var canvasY = rowCenter[index] + (content.anchoredPosition.y - restContentY);
            var shift = 0f;
            if (canvasY + half > viewTop) shift = canvasY + half - viewTop;
            else if (canvasY - half < viewBottom) shift = canvasY - half - viewBottom;
            if (Mathf.Abs(shift) < 0.5f) return;
            var pos = content.anchoredPosition;
            pos.y -= shift;
            content.anchoredPosition = pos;
        }

        private void Build(string title, IReadOnlyList<SettingsRow> specs)
        {
            ScreenKit.Dim(transform);
            ScreenKit.Label(ScreenKit.Centered(transform, "Title", 1000f, TitleHeight, TitleCenter), title, 40,
                ScreenKit.Paint, font, TextAnchor.MiddleCenter);

            var slots = Layout(specs, out var lastRowY, out var childBottom);
            var naturalBack = lastRowY - BackHeight - 30f;
            var backY = Mathf.Max(naturalBack, PinnedBackY);
            viewTop = TitleBottom;
            viewBottom = backY + BackHeight * 0.5f;
            var viewHeight = viewTop - viewBottom;
            var viewCenter = (viewTop + viewBottom) * 0.5f;
            viewport = ScreenKit.Centered(transform, "Viewport", ViewportWidth, viewHeight, viewCenter);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var contentTop = viewTop;
            var contentBottom = Mathf.Min(childBottom, viewBottom);
            var contentHeight = Mathf.Max(1f, contentTop - contentBottom);
            var anchorY = -contentBottom / contentHeight;
            content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.gameObject.layer = gameObject.layer;
            content.anchorMin = content.anchorMax = new Vector2(.5f, .5f);
            content.pivot = new Vector2(.5f, anchorY);
            content.sizeDelta = new Vector2(ViewportWidth, contentHeight);
            restContentY = -viewCenter;
            content.anchoredPosition = new Vector2(0f, restContentY);

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = naturalBack < PinnedBackY;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 35f;

            var interactiveCount = CountInteractive(specs);
            rows = new SettingsRow[interactiveCount];
            rowSliders = new Slider[interactiveCount];
            rowButtons = new Button[interactiveCount];
            values = new Text[interactiveCount];
            markers = new GameObject[interactiveCount];
            rowCenter = new float[interactiveCount];
            var interactiveIndex = 0;
            var sectionIndex = 0;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var spec = slot.Spec;
                if (slot.Section)
                {
                    var header = Placed(content, "Section" + sectionIndex, RowWidth, 22f, slot.Y, anchorY);
                    ScreenKit.Label(ScreenKit.Box(header, "Label", 0, 0, RowWidth, 22), spec.Label, 11, ScreenKit.Muted,
                        font, TextAnchor.MiddleLeft);
                    ScreenKit.Fill(ScreenKit.Box(header, "Divider", 0, 21, RowWidth, 1), ScreenKit.Line);
                    sectionIndex++;
                    continue;
                }

                rows[interactiveIndex] = spec;
                rowCenter[interactiveIndex] = slot.Y;
                var row = Placed(content, "Row" + interactiveIndex, RowWidth, RowHeight, slot.Y, anchorY);
                ScreenKit.Fill(row, ScreenKit.Backing).raycastTarget = !string.IsNullOrEmpty(spec.Tooltip);
                var marker = ScreenKit.Box(row, "Marker", 0, 0, 2, RowHeight);
                ScreenKit.Fill(marker, ScreenKit.Paint);
                marker.gameObject.SetActive(interactiveIndex == 0);
                markers[interactiveIndex] = marker.gameObject;
                var labelWidth = spec.IsSlider ? 110f : 220f;
                ScreenKit.Label(ScreenKit.Box(row, "Label", 14, 0, labelWidth, RowHeight), spec.Label, 11,
                    ScreenKit.Ink, font);

                var rowIndex = interactiveIndex;
                Text valueText;
                if (spec.IsSlider)
                {
                    valueText = ScreenKit.Label(ScreenKit.Box(row, "Value", 340, 0, 66, RowHeight), spec.ValueText,
                        11, ScreenKit.Muted, font, TextAnchor.MiddleRight);
                    rowSliders[rowIndex] = BuildSlider(row, spec.SliderValue, value =>
                    {
                        spec.OnSlider(value);
                        valueText.text = spec.ValueText;
                    });
                }
                else
                {
                    var control = ScreenKit.Box(row, "Control", 130, 0, 276, RowHeight);
                    var valueColor = spec.IsAction && !spec.IsDone ? ScreenKit.Ink : ScreenKit.Muted;
                    valueText = ScreenKit.Label(ScreenKit.Box(row, "Value", 130, 0, 276, RowHeight), spec.ValueText,
                        11, valueColor, font, TextAnchor.MiddleRight);
                    rowButtons[rowIndex] = ScreenKit.Button(control, () => ActivateRow(rowIndex));
                    if (spec.IsDone) rowButtons[rowIndex].interactable = false;
                }

                if (!string.IsNullOrEmpty(spec.Tooltip)) BuildTooltip(row, spec.Tooltip);
                values[rowIndex] = valueText;
                interactiveIndex++;
            }
            var back = ScreenKit.Centered(transform, "Back", 216f, BackHeight, backY);
            ScreenKit.Fill(back, ScreenKit.Backing);
            ScreenKit.Button(back, Close);
            ScreenKit.Frame(back);
            ScreenKit.Label(ScreenKit.Box(back, "Option", 14, 0, 140, BackHeight), "BACK", 11, ScreenKit.Ink, font);
            ScreenKit.Label(ScreenKit.Box(back, "Key", 140, 0, 62, BackHeight), "ESC", 11, ScreenKit.Muted, font,
                TextAnchor.MiddleRight);
        }

        private readonly struct Slot
        {
            public readonly bool Section;
            public readonly float Y;
            public readonly SettingsRow Spec;

            public Slot(bool section, float y, SettingsRow spec)
            {
                Section = section;
                Y = y;
                Spec = spec;
            }
        }

        private static List<Slot> Layout(IReadOnlyList<SettingsRow> specs, out float lastRowY, out float childBottom)
        {
            var slots = new List<Slot>(specs.Count);
            var cursorY = 180f;
            lastRowY = 0f;
            childBottom = float.PositiveInfinity;
            var interactive = 0;
            for (var i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec.IsSection)
                {
                    var headerY = interactive > 0 ? cursorY + 4f : cursorY;
                    slots.Add(new Slot(true, headerY, spec));
                    childBottom = Mathf.Min(childBottom, headerY - 11f);
                    cursorY = headerY - 38f;
                    continue;
                }

                slots.Add(new Slot(false, cursorY, spec));
                childBottom = Mathf.Min(childBottom, cursorY - RowHeight * 0.5f);
                lastRowY = cursorY;
                cursorY -= 44f;
                interactive++;
            }
            return slots;
        }

        private static RectTransform Placed(Transform parent, string name, float width, float height, float y,
            float anchorY)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, anchorY);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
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
