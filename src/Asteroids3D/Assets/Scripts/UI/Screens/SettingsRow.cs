using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Screens
{
    public sealed class SettingsRow
    {
        private enum Kind { Slider, Toggle, Choice, Button, Link, Section }

        private readonly Kind kind;
        private readonly string label;
        private readonly string tooltip;
        private readonly Action<float> onSlider;
        private readonly Action<bool> onToggle;
        private readonly Action<int> onChoice;
        private readonly Action onButton;
        private readonly IReadOnlyList<string> options;
        private readonly string buttonActionText;
        private readonly string buttonDoneText;
        private float sliderValue;
        private bool toggleOn;
        private int choiceIndex;
        private bool buttonDone;

        private SettingsRow(string label, float value, Action<float> changed)
        {
            kind = Kind.Slider;
            this.label = label;
            sliderValue = value;
            onSlider = changed;
        }

        private SettingsRow(string label, bool value, Action<bool> changed, string tooltip)
        {
            kind = Kind.Toggle;
            this.label = label;
            this.tooltip = tooltip;
            toggleOn = value;
            onToggle = changed;
        }

        private SettingsRow(string label, IReadOnlyList<string> options, int index, Action<int> changed, string tooltip)
        {
            kind = Kind.Choice;
            this.label = label;
            this.tooltip = tooltip;
            this.options = options;
            choiceIndex = index;
            onChoice = changed;
        }

        private SettingsRow(string label, string actionText, string doneText, bool done, Action pressed, string tooltip)
        {
            kind = Kind.Button;
            this.label = label;
            this.tooltip = tooltip;
            buttonActionText = actionText;
            buttonDoneText = doneText;
            buttonDone = done;
            onButton = pressed;
        }

        private SettingsRow(string label, string actionText, Action pressed, string tooltip)
        {
            kind = Kind.Link;
            this.label = label;
            this.tooltip = tooltip;
            buttonActionText = actionText;
            onButton = pressed;
        }

        private SettingsRow(string label)
        {
            kind = Kind.Section;
            this.label = label;
        }

        public static SettingsRow Slider(string label, float value, Action<float> changed)
        {
            if (changed == null) throw new ArgumentException("A slider needs a callback.", nameof(changed));
            return new SettingsRow(label, value, changed);
        }

        public static SettingsRow Toggle(string label, bool value, Action<bool> changed, string tooltip = null)
        {
            if (changed == null) throw new ArgumentException("A toggle needs a callback.", nameof(changed));
            return new SettingsRow(label, value, changed, tooltip);
        }

        public static SettingsRow Choice(string label, IReadOnlyList<string> options, int index, Action<int> changed,
            string tooltip = null)
        {
            if (changed == null) throw new ArgumentException("A choice needs a callback.", nameof(changed));
            if (options == null || options.Count == 0)
                throw new ArgumentException("A choice needs at least one option.", nameof(options));
            if (index < 0 || index >= options.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return new SettingsRow(label, options, index, changed, tooltip);
        }

        public static SettingsRow Button(string label, string actionText, string doneText, bool done, Action pressed,
            string tooltip = null)
        {
            if (pressed == null) throw new ArgumentException("A button needs a callback.", nameof(pressed));
            if (string.IsNullOrWhiteSpace(actionText))
                throw new ArgumentException("A button needs action text.", nameof(actionText));
            if (string.IsNullOrWhiteSpace(doneText))
                throw new ArgumentException("A button needs done text.", nameof(doneText));
            return new SettingsRow(label, actionText, doneText, done, pressed, tooltip);
        }

        public static SettingsRow Link(string label, string actionText, Action pressed, string tooltip = null)
        {
            if (pressed == null) throw new ArgumentException("A link needs a callback.", nameof(pressed));
            if (string.IsNullOrWhiteSpace(actionText))
                throw new ArgumentException("A link needs action text.", nameof(actionText));
            return new SettingsRow(label, actionText, pressed, tooltip);
        }

        public static SettingsRow Section(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("A section needs a label.", nameof(label));
            return new SettingsRow(label);
        }

        internal string Label => label;

        internal string Tooltip => tooltip;

        internal bool IsSlider => kind == Kind.Slider;

        internal bool IsSection => kind == Kind.Section;

        internal bool IsButton => kind == Kind.Button;

        internal bool IsAction => kind == Kind.Button || kind == Kind.Link;

        internal bool IsDone => kind == Kind.Button && buttonDone;

        internal float SliderValue => sliderValue;

        internal string ValueText => kind switch
        {
            Kind.Slider => Mathf.RoundToInt(sliderValue * 100f) + "%",
            Kind.Toggle => toggleOn ? "ON" : "OFF",
            Kind.Button => buttonDone ? buttonDoneText : buttonActionText,
            Kind.Link => buttonActionText,
            Kind.Section => string.Empty,
            _ => options[choiceIndex]
        };

        internal void OnSlider(float value)
        {
            sliderValue = value;
            onSlider(value);
        }

        internal void Click()
        {
            switch (kind)
            {
                case Kind.Toggle:
                    Flip();
                    break;
                case Kind.Choice:
                    var next = (choiceIndex + 1) % options.Count;
                    if (next == choiceIndex) return;
                    choiceIndex = next;
                    onChoice(choiceIndex);
                    break;
                case Kind.Button:
                    if (buttonDone) return;
                    buttonDone = true;
                    onButton();
                    break;
                case Kind.Link:
                    onButton();
                    break;
            }
        }

        internal void Step(int direction)
        {
            if (kind == Kind.Button || kind == Kind.Link || kind == Kind.Section) return;
            if (kind == Kind.Toggle)
            {
                if (direction != 0) Flip();
                return;
            }

            if (kind != Kind.Choice) return;
            var next = choiceIndex + direction;
            if (next < 0 || next >= options.Count) return;
            choiceIndex = next;
            onChoice(choiceIndex);
        }

        private void Flip()
        {
            toggleOn = !toggleOn;
            onToggle(toggleOn);
        }
    }
}
