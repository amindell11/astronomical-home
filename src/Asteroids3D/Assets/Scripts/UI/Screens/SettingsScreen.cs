using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private readonly List<Row> rows = new();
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
            if (rows.All(row => row.IsSection))
                throw new ArgumentException("At least one interactive row is required.", nameof(rows));

            var go = new GameObject("SettingsScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ScreenKit.Canvas(go, rows.Any(row => row.IsSection) ? CanvasScaler.ScreenMatchMode.Expand
                : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight);
            var screen = go.AddComponent<SettingsScreen>();
            screen.font = font;
            screen.Build(title, rows);
            screen.BindKeys();
            return screen;
        }

        public void Close() => Closed = true;

        public void Step(int direction)
        {
            var row = rows[Selected];
            if (row.Slider)
            {
                row.Slider.value = Mathf.Clamp01(row.Slider.value + direction * 0.1f);
                return;
            }

            row.Spec.Step(direction);
            row.Value.text = row.Spec.ValueText;
        }

        private static void Activate(Row row)
        {
            row.Spec.Click();
            row.Value.text = row.Spec.ValueText;
            if (!row.Spec.IsDone) return;
            row.Value.color = ScreenKit.Muted;
            row.Button.interactable = false;
        }

        public void Select(int row)
        {
            Selected = Mathf.Clamp(row, 0, rows.Count - 1);
            for (var i = 0; i < rows.Count; i++)
                rows[i].Marker.SetActive(i == Selected);
            Reveal(rows[Selected].Center);
        }

        private void Reveal(float center)
        {
            if (!scroll.vertical) return;
            var half = RowHeight * 0.5f;
            var canvasY = center + (content.anchoredPosition.y - restContentY);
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

            var centers = Layout(specs, out var lastRowY, out var childBottom);
            var naturalBack = lastRowY - BackHeight - 30f;
            var backY = Mathf.Max(naturalBack, PinnedBackY);
            viewTop = TitleBottom;
            viewBottom = backY + BackHeight * 0.5f;
            var viewHeight = viewTop - viewBottom;
            var viewCenter = (viewTop + viewBottom) * 0.5f;
            var viewport = ScreenKit.Centered(transform, "Viewport", ViewportWidth, viewHeight, viewCenter);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();

            var contentBottom = Mathf.Min(childBottom, viewBottom);
            var contentHeight = Mathf.Max(1f, viewTop - contentBottom);
            var anchorY = -contentBottom / contentHeight;
            restContentY = -viewCenter;
            content = ScreenKit.Centered(viewport, "Content", ViewportWidth, contentHeight, restContentY);
            content.pivot = new Vector2(.5f, anchorY);

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = naturalBack < PinnedBackY;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 35f;

            var sections = 0;
            for (var i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec.IsSection)
                {
                    var header = Placed("Section" + sections++, 22f, centers[i], anchorY);
                    ScreenKit.Label(ScreenKit.Box(header, "Label", 0, 0, RowWidth, 22), spec.Label, 11, ScreenKit.Muted,
                        font);
                    ScreenKit.Fill(ScreenKit.Box(header, "Divider", 0, 21, RowWidth, 1), ScreenKit.Line);
                    continue;
                }

                BuildRow(spec, centers[i], anchorY);
            }
            ScreenKit.Option(transform, "Back", "BACK", "ESC", backY, font, Close);
        }

        private void BuildRow(SettingsRow spec, float center, float anchorY)
        {
            var rect = Placed("Row" + rows.Count, RowHeight, center, anchorY);
            ScreenKit.Fill(rect, ScreenKit.Backing).raycastTarget = !string.IsNullOrEmpty(spec.Tooltip);
            var marker = ScreenKit.Box(rect, "Marker", 0, 0, 2, RowHeight);
            ScreenKit.Fill(marker, ScreenKit.Paint);
            marker.gameObject.SetActive(rows.Count == 0);
            var row = new Row { Spec = spec, Center = center, Marker = marker.gameObject };
            rows.Add(row);
            ScreenKit.Label(ScreenKit.Box(rect, "Label", 14, 0, spec.IsSlider ? 110f : 220f, RowHeight), spec.Label, 11,
                ScreenKit.Ink, font);

            if (spec.IsSlider)
            {
                row.Value = ScreenKit.Label(ScreenKit.Box(rect, "Value", 340, 0, 66, RowHeight), spec.ValueText, 11,
                    ScreenKit.Muted, font, TextAnchor.MiddleRight);
                row.Slider = BuildSlider(rect, spec.SliderValue, value =>
                {
                    spec.OnSlider(value);
                    row.Value.text = spec.ValueText;
                });
            }
            else
            {
                var control = ScreenKit.Box(rect, "Control", 130, 0, 276, RowHeight);
                row.Value = ScreenKit.Label(ScreenKit.Box(rect, "Value", 130, 0, 276, RowHeight), spec.ValueText, 11,
                    spec.IsAction && !spec.IsDone ? ScreenKit.Ink : ScreenKit.Muted, font, TextAnchor.MiddleRight);
                row.Button = ScreenKit.Button(control, () => Activate(row));
                row.Button.interactable = !spec.IsDone;
            }

            if (!string.IsNullOrEmpty(spec.Tooltip)) BuildTooltip(rect, spec.Tooltip);
        }

        private sealed class Row
        {
            public SettingsRow Spec;
            public float Center;
            public GameObject Marker;
            public Text Value;
            public Slider Slider;
            public Button Button;
        }

        // The centre height of each row and section header, from the top down.
        private static float[] Layout(IReadOnlyList<SettingsRow> specs, out float lastRowY, out float childBottom)
        {
            var centers = new float[specs.Count];
            var cursorY = 180f;
            lastRowY = 0f;
            childBottom = float.PositiveInfinity;
            var underRow = false;
            for (var i = 0; i < specs.Count; i++)
            {
                if (specs[i].IsSection)
                {
                    centers[i] = underRow ? cursorY + 4f : cursorY;
                    childBottom = Mathf.Min(childBottom, centers[i] - 11f);
                    cursorY = centers[i] - 38f;
                    continue;
                }

                centers[i] = cursorY;
                childBottom = Mathf.Min(childBottom, cursorY - RowHeight * 0.5f);
                lastRowY = cursorY;
                cursorY -= 44f;
                underRow = true;
            }
            return centers;
        }

        private RectTransform Placed(string name, float height, float y, float anchorY)
        {
            var rect = ScreenKit.Centered(content, name, RowWidth, height, y);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, anchorY);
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
            ScreenKit.Stretch(fill);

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
            var keys = gameObject.AddComponent<ScreenKeys>();
            keys.Listen("Back", Close, "<Keyboard>/escape", "<Gamepad>/buttonEast", "<Gamepad>/start");
            keys.Listen("Up", () => Select(Selected - 1), "<Keyboard>/upArrow", "<Gamepad>/dpad/up");
            keys.Listen("Down", () => Select(Selected + 1), "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            keys.Listen("Left", () => Step(-1), "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
            keys.Listen("Right", () => Step(1), "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
            keys.Listen("Activate", () =>
            {
                if (rows[Selected].Spec.IsAction) Activate(rows[Selected]);
            }, "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        }
    }
}
