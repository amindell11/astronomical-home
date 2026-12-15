using System;
using UnityEngine;

namespace UI.Comms
{
    public readonly struct CommMessage
    {
        public string Speaker { get; }
        public Color SpeakerColor { get; }
        public string Text { get; }
        public Sprite Portrait { get; }
        public Sprite InlineIcon { get; }
        public Color InlineIconColor { get; }

        public CommMessage(string speaker, Color speakerColor, string text, Sprite portrait = null,
            Sprite inlineIcon = null, Color inlineIconColor = default)
        {
            Speaker = speaker ?? throw new ArgumentNullException(nameof(speaker));
            SpeakerColor = speakerColor;
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Portrait = portrait;
            InlineIcon = inlineIcon;
            InlineIconColor = inlineIconColor;
        }

        public string Plain => Speaker + ": " + Text;
    }
}
