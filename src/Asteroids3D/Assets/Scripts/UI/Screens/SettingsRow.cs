using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Screens
{
    public sealed class SettingsRow
    {
        private static readonly string[] OffOn = { "OFF", "ON" };

        private Action<float> slid;
        private IReadOnlyList<string> options;
        private Action<int> chosen;
        private int choice;
        private bool wraps;
        private Action pressed;
        private string actionText;
        private string doneText;

        private SettingsRow(string label, string tooltip = null)
        {
            Label = label;
            Tooltip = tooltip;
        }

        public static SettingsRow Slider(string label, float value, Action<float> changed)
        {
            if (changed == null) throw new ArgumentException("A slider needs a callback.", nameof(changed));
            return new SettingsRow(label) { SliderValue = value, slid = changed };
        }

        public static SettingsRow Toggle(string label, bool value, Action<bool> changed, string tooltip = null)
        {
            if (changed == null) throw new ArgumentException("A toggle needs a callback.", nameof(changed));
            return new SettingsRow(label, tooltip)
            {
                options = OffOn, choice = value ? 1 : 0, wraps = true, chosen = index => changed(index == 1),
            };
        }

        public static SettingsRow Choice(string label, IReadOnlyList<string> options, int index, Action<int> changed,
            string tooltip = null)
        {
            if (changed == null) throw new ArgumentException("A choice needs a callback.", nameof(changed));
            if (options == null || options.Count == 0)
                throw new ArgumentException("A choice needs at least one option.", nameof(options));
            if (index < 0 || index >= options.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return new SettingsRow(label, tooltip) { options = options, choice = index, chosen = changed };
        }

        public static SettingsRow Button(string label, string actionText, string doneText, bool done, Action pressed,
            string tooltip = null)
        {
            if (string.IsNullOrWhiteSpace(doneText))
                throw new ArgumentException("A button needs done text.", nameof(doneText));
            var row = Link(label, actionText, pressed, tooltip);
            row.doneText = doneText;
            row.IsDone = done;
            return row;
        }

        public static SettingsRow Link(string label, string actionText, Action pressed, string tooltip = null)
        {
            if (pressed == null) throw new ArgumentException("An action needs a callback.", nameof(pressed));
            if (string.IsNullOrWhiteSpace(actionText))
                throw new ArgumentException("An action needs action text.", nameof(actionText));
            return new SettingsRow(label, tooltip) { actionText = actionText, pressed = pressed };
        }

        public static SettingsRow Section(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("A section needs a label.", nameof(label));
            return new SettingsRow(label) { IsSection = true };
        }

        internal string Label { get; }

        internal string Tooltip { get; }

        internal bool IsSection { get; private set; }

        internal bool IsSlider => slid != null;

        internal bool IsAction => pressed != null;

        internal bool IsDone { get; private set; }

        internal float SliderValue { get; private set; }

        internal string ValueText =>
            IsSlider ? Mathf.RoundToInt(SliderValue * 100f) + "%" :
            IsAction ? IsDone ? doneText : actionText :
            options[choice];

        internal void OnSlider(float value)
        {
            SliderValue = value;
            slid(value);
        }

        internal void Click()
        {
            if (!IsAction)
            {
                var next = (choice + 1) % options.Count;
                if (next != choice) Choose(next);
            }
            else if (!IsDone)
            {
                IsDone = doneText != null;
                pressed();
            }
        }

        internal void Step(int direction)
        {
            if (IsAction) return;
            var next = choice + direction;
            if (wraps) next = (next + options.Count) % options.Count;
            if (next >= 0 && next < options.Count) Choose(next);
        }

        private void Choose(int index)
        {
            choice = index;
            chosen(index);
        }
    }
}
