using UnityEngine;
using UnityEngine.UI;

namespace UI.Comms
{
    internal sealed class RadioCommView : ICommView
    {
        private readonly Image portrait;
        private readonly RectTransform audioOnly;
        private readonly Image[] waveform;
        private readonly Text caption;
        private readonly Image[] chipBorder;
        private readonly Image hairline;
        private readonly Text header;
        private readonly RectTransform meter;
        private readonly Image[] meterBars;
        private readonly Text body;
        private readonly Image inlineIcon;
        private string headerPlain = string.Empty;
        private string bodyPlain = string.Empty;
        private Color accent;
        private Color inlineIconBaseColor = Color.white;
        private int inlineIconCharIndex = -1;
        private int revealedChars = -1;
        private float revealDuration;

        internal RadioCommView(Transform root, Font font, Material textMaterial, Material portraitMaterial)
        {
            var slot = Nest(root, "CommSlot", new Vector2(-144f, 96f), new Vector2(288f, 46f), Vector2.zero);
            slot.anchorMin = slot.anchorMax = new Vector2(.5f, 0f);
            slot.anchoredPosition = new Vector2(-144f, 96f);

            var portraitContainer = Nest(slot, "PortraitContainer", Vector2.zero, new Vector2(46f, 46f), Vector2.zero);
            portraitContainer.gameObject.AddComponent<RectMask2D>();
            portrait = Quad(Nest(portraitContainer, "Portrait", new Vector2(-23.42f, -96.18f),
                new Vector2(83.84f, 151.38f), Vector2.zero), portraitMaterial);
            portrait.preserveAspect = true;
            portrait.enabled = false;

            audioOnly = Nest(slot, "AudioOnly", Vector2.zero, new Vector2(46f, 46f), Vector2.zero);
            waveform = new Image[13];
            for (var i = 0; i < waveform.Length; i++)
                waveform[i] = Quad(Nest(audioOnly, "Bar", new Vector2(4.9f + i * 2.9f, 27f), new Vector2(1.3f, 0f),
                    new Vector2(0f, .5f)));
            caption = Label(Nest(audioOnly, "Caption", new Vector2(0f, 3f), new Vector2(46f, 7f), Vector2.zero),
                font, textMaterial, 5, TextAnchor.MiddleCenter, false);
            caption.text = "AUDIO ONLY";
            audioOnly.gameObject.SetActive(false);

            var border = Nest(slot, "ChipBorder", Vector2.zero, new Vector2(46f, 46f), Vector2.zero);
            chipBorder = new[]
            {
                Quad(Nest(border, "Top", new Vector2(0f, 45f), new Vector2(46f, 1f), Vector2.zero)),
                Quad(Nest(border, "Bottom", new Vector2(0f, 0f), new Vector2(46f, 1f), Vector2.zero)),
                Quad(Nest(border, "Left", new Vector2(0f, 1f), new Vector2(1f, 44f), Vector2.zero)),
                Quad(Nest(border, "Right", new Vector2(45f, 1f), new Vector2(1f, 44f), Vector2.zero)),
            };

            hairline = Quad(Nest(slot, "Hairline", new Vector2(53f, 37.5f), new Vector2(235f, .625f), Vector2.zero));
            header = Label(Nest(slot, "Header", new Vector2(53f, 39f), new Vector2(235f, 9f), Vector2.zero),
                font, textMaterial, 7, TextAnchor.LowerLeft, true);
            header.horizontalOverflow = HorizontalWrapMode.Overflow;

            meter = Nest(slot, "Meter", new Vector2(53f, 41.25f), new Vector2(10f, 4.5f), Vector2.zero);
            meterBars = new Image[4];
            for (var i = 0; i < meterBars.Length; i++)
                meterBars[i] = Quad(Nest(meter, "Bar", new Vector2(i * (1.6f + 1.1f), 0f), new Vector2(1.6f, 0f),
                    Vector2.zero));

            body = Label(Nest(slot, "Body", new Vector2(53f, 35f), new Vector2(235f, 34f), new Vector2(0f, 1f)),
                font, textMaterial, 10, TextAnchor.UpperLeft, true);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            inlineIcon = Quad(Nest(slot, "Inline icon", Vector2.zero, Vector2.one * 12f, Vector2.one * .5f));
            inlineIcon.preserveAspect = true;
            inlineIcon.enabled = false;
        }

        internal Sprite Portrait => portrait.enabled ? portrait.sprite : null;
        internal bool AudioOnly => audioOnly.gameObject.activeSelf;
        internal string Header => headerPlain;
        internal Color Accent => accent;
        internal string Body => bodyPlain;
        internal float HairlineWidth => hairline.rectTransform.sizeDelta.x;
        internal int RevealedChars => revealedChars;
        internal string RenderedBody => body.text;
        internal Sprite InlineIcon => inlineIcon.enabled ? inlineIcon.sprite : null;
        internal float MeterHeight(int bar) => meterBars[bar].rectTransform.sizeDelta.y;

        public void Show(CommMessage message)
        {
            var hasPortrait = message.Portrait != null;
            accent = new Color(message.SpeakerColor.r, message.SpeakerColor.g, message.SpeakerColor.b, 1f);

            portrait.sprite = message.Portrait;
            portrait.enabled = hasPortrait;
            audioOnly.gameObject.SetActive(!hasPortrait);

            var channel = hasPortrait ? "INT" : "EXT";
            var speaker = message.Speaker.ToUpperInvariant();
            headerPlain = channel + " // " + speaker;
            header.text = "<color=#FFFFFFCC>" + channel + " // </color><color=#" +
                ColorUtility.ToHtmlStringRGBA(accent) + ">" + speaker + "</color>";

            caption.color = new Color(accent.r, accent.g, accent.b, .75f);
            for (var i = 0; i < meterBars.Length; i++) meterBars[i].color = accent;
            for (var i = 0; i < waveform.Length; i++) waveform[i].color = accent;

            meter.anchoredPosition = new Vector2(53f + header.preferredWidth + 3.5f, 41.25f);

            bodyPlain = message.Text;
            const string token = "[mod icon]";
            const string space = "\u00A0\u00A0\u00A0\u00A0";
            inlineIcon.sprite = message.InlineIcon;
            inlineIcon.enabled = message.InlineIcon != null;
            inlineIconCharIndex = inlineIcon.enabled ? bodyPlain.IndexOf(token, System.StringComparison.Ordinal) : -1;
            if (inlineIconCharIndex >= 0)
                bodyPlain = bodyPlain.Replace(token, space);

            revealDuration = Mathf.Min(.9f, bodyPlain.Length / 90f);
            revealedChars = -1;

            if (!inlineIcon.enabled) return;
            inlineIconBaseColor = message.InlineIconColor.a > 0f ? message.InlineIconColor : Color.white;
            inlineIcon.color = inlineIconBaseColor;
            inlineIcon.rectTransform.anchoredPosition = new Vector2(meter.anchoredPosition.x + 14f, 43.5f);
            if (inlineIconCharIndex < 0) return;

            body.text = bodyPlain;
            PlaceInlineIcon(inlineIconCharIndex, space.Length);
        }

        private void PlaceInlineIcon(int index, int length)
        {
            var rect = body.rectTransform;
            if (rect.rect.width <= 0f || rect.rect.height <= 0f || !body.font) return;
            var generator = body.cachedTextGenerator;
            if (!generator.Populate(body.text, body.GetGenerationSettings(rect.rect.size))) return;
            var characters = generator.characters;
            var last = index + length - 1;
            if (characters.Count <= last || generator.lineCount == 0) return;
            var start = characters[index].cursorPos.x;
            var end = characters[last].cursorPos.x + characters[last].charWidth;
            if (end <= start) return;

            var lines = generator.lines;
            var line = lines[0];
            for (var i = 1; i < lines.Count && lines[i].startCharIdx <= index; i++)
                line = lines[i];
            if (line.height <= 0) return;
            var centre = new Vector2((start + end) * .5f, line.topY - line.height * .5f) / body.pixelsPerUnit;
            inlineIcon.rectTransform.anchoredPosition = rect.anchoredPosition + centre;
        }

        public void Tick(float playbackTime, float elapsed)
        {
            var flash = 1f - Mathf.Clamp01(elapsed / .12f);
            var border = Color.Lerp(new Color(accent.r, accent.g, accent.b, .9f), Color.white, flash);
            for (var i = 0; i < chipBorder.Length; i++) chipBorder[i].color = border;
            hairline.color = Color.Lerp(accent, Color.white, flash);
            var sweep = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .18f));
            hairline.rectTransform.sizeDelta = new Vector2(235f * sweep, .625f);

            var revealProgress = revealDuration > 0f ? Mathf.Clamp01((elapsed - .06f) / revealDuration) : 1f;
            var count = Mathf.FloorToInt(revealProgress * bodyPlain.Length);
            if (count != revealedChars)
            {
                revealedChars = count;
                body.text = count >= bodyPlain.Length
                    ? bodyPlain
                    : bodyPlain.Substring(0, count) + "<color=#FFFFFF00>" + bodyPlain.Substring(count) + "</color>";

                if (inlineIconCharIndex >= 0)
                {
                    var icon = inlineIconBaseColor;
                    icon.a = count > inlineIconCharIndex ? inlineIconBaseColor.a : 0f;
                    inlineIcon.color = icon;
                }
            }

            var revealEnd = .06f + revealDuration;
            var energy = Mathf.Lerp(1f, .35f, Mathf.Clamp01((elapsed - revealEnd) / .25f));
            for (var i = 0; i < meterBars.Length; i++)
            {
                var size = meterBars[i].rectTransform.sizeDelta;
                var level = Mathf.Lerp(.3f, 1f,
                    .5f + .5f * Mathf.Sin(playbackTime * (9f + 2.3f * i) + i * 1.7f));
                size.y = 4.5f * level * energy;
                meterBars[i].rectTransform.sizeDelta = size;
            }

            if (!audioOnly.gameObject.activeSelf) return;
            for (var i = 0; i < waveform.Length; i++)
            {
                var env = 1f - Mathf.Abs(i - 6) / 7f;
                var size = waveform[i].rectTransform.sizeDelta;
                var level = Mathf.Lerp(.35f, 1f,
                    .5f + .5f * Mathf.Sin(playbackTime * (7f + 1.9f * (i % 5)) + i * 1.3f));
                size.y = 21f * env * level * energy;
                waveform[i].rectTransform.sizeDelta = size;
            }
        }

        public void Clear()
        {
            header.text = string.Empty;
            headerPlain = string.Empty;
            body.text = string.Empty;
            bodyPlain = string.Empty;
            revealedChars = -1;
            inlineIconCharIndex = -1;
            inlineIcon.enabled = false;
            inlineIcon.sprite = null;
            portrait.sprite = null;
            portrait.enabled = false;
            audioOnly.gameObject.SetActive(false);
        }

        private static RectTransform Nest(Transform parent, string name, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Quad(RectTransform rect, Material material = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = Color.white;
            if (material) image.material = material;
            return image;
        }

        private static Text Label(RectTransform rect, Font font, Material textMaterial, int fontSize,
            TextAnchor alignment, bool richText)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.material = textMaterial;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.alignment = alignment;
            label.supportRichText = richText;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
    }
}
