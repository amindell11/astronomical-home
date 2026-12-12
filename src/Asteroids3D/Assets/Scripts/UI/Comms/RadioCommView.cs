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
        private readonly Image hairline;
        private readonly Text header;
        private readonly RectTransform meter;
        private readonly Image[] meterBars;
        private readonly Text body;
        private readonly Image inlineIcon;
        private string headerPlain = string.Empty;
        private Color accent;

        internal RadioCommView(Transform root, Font font, Material textMaterial, Material portraitMaterial)
        {
            portrait = Quad(Nest(root, "Portrait", new Vector2(12.5f, -28.75f), new Vector2(110.6f, 200f),
                Vector2.zero), portraitMaterial);
            portrait.preserveAspect = true;
            portrait.enabled = false;

            audioOnly = Nest(root, "AudioOnly", new Vector2(14f, 90f), new Vector2(106f, 44f), Vector2.zero);
            waveform = new Image[13];
            for (var i = 0; i < waveform.Length; i++)
                waveform[i] = Quad(Nest(audioOnly, "Bar", new Vector2(13.5f + i * 6.6f, 30f), new Vector2(2.4f, 0f),
                    new Vector2(0f, .5f)));
            caption = Label(Nest(audioOnly, "Caption", new Vector2(0f, 4f), new Vector2(106f, 8f), Vector2.zero),
                font, textMaterial, 6, TextAnchor.MiddleCenter, false);
            caption.text = "AUDIO ONLY";
            audioOnly.gameObject.SetActive(false);

            hairline = Quad(Nest(root, "Hairline", new Vector2(127.5f, 122.5f), new Vector2(400f, .625f),
                Vector2.zero));
            header = Label(Nest(root, "Header", new Vector2(127.5f, 124.5f), new Vector2(300f, 10f), Vector2.zero),
                font, textMaterial, 8, TextAnchor.LowerLeft, true);
            header.horizontalOverflow = HorizontalWrapMode.Overflow;

            meter = Nest(root, "Meter", new Vector2(127.5f, 125.5f), new Vector2(11.35f, 6f), Vector2.zero);
            meterBars = new Image[4];
            for (var i = 0; i < meterBars.Length; i++)
                meterBars[i] = Quad(Nest(meter, "Bar", new Vector2(i * (1.9f + 1.25f), 0f), new Vector2(1.9f, 0f),
                    Vector2.zero));

            body = Label(Nest(root, "Body", new Vector2(127.5f, 119.5f), new Vector2(400f, 30f), new Vector2(0f, 1f)),
                font, textMaterial, 11, TextAnchor.UpperLeft, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            inlineIcon = Quad(Nest(root, "Inline icon", Vector2.zero, Vector2.one * 14f, Vector2.one * .5f));
            inlineIcon.preserveAspect = true;
            inlineIcon.enabled = false;
        }

        internal Sprite Portrait => portrait.enabled ? portrait.sprite : null;
        internal bool AudioOnly => audioOnly.gameObject.activeSelf;
        internal string Header => headerPlain;
        internal Color Accent => accent;
        internal string Body => body.text;
        internal Sprite InlineIcon => inlineIcon.enabled ? inlineIcon.sprite : null;
        internal float MeterHeight(int bar) => meterBars[bar].rectTransform.sizeDelta.y;

        public void Show(CommMessage message)
        {
            var hasPortrait = message.Portrait != null;
            accent = hasPortrait
                ? new Color(1f, 1f, 1f, .85f)
                : new Color(message.SpeakerColor.r, message.SpeakerColor.g, message.SpeakerColor.b, 1f);

            portrait.sprite = message.Portrait;
            portrait.enabled = hasPortrait;
            audioOnly.gameObject.SetActive(!hasPortrait);

            var channel = hasPortrait ? "INT" : "EXT";
            var speaker = message.Speaker.ToUpperInvariant();
            headerPlain = channel + " // " + speaker;
            var speakerHex = hasPortrait ? "FFFFFF9E" : ColorUtility.ToHtmlStringRGBA(accent);
            header.text = "<color=#FFFFFFCC>" + channel + " // </color><color=#" + speakerHex + ">" + speaker +
                "</color>";

            hairline.color = accent;
            caption.color = new Color(accent.r, accent.g, accent.b, .75f);
            for (var i = 0; i < meterBars.Length; i++) meterBars[i].color = accent;
            for (var i = 0; i < waveform.Length; i++) waveform[i].color = accent;

            meter.anchoredPosition = new Vector2(127.5f + header.preferredWidth + 4f, 125.5f);

            body.text = message.Text;
            inlineIcon.sprite = message.InlineIcon;
            inlineIcon.enabled = message.InlineIcon != null;
            if (!inlineIcon.enabled) return;

            inlineIcon.color = message.InlineIconColor.a > 0f ? message.InlineIconColor : Color.white;
            inlineIcon.rectTransform.anchoredPosition = new Vector2(meter.anchoredPosition.x + 16f, 125f);
            const string token = "[mod icon]";
            const string space = "\u00A0\u00A0\u00A0\u00A0";
            var index = body.text.IndexOf(token, System.StringComparison.Ordinal);
            if (index < 0) return;
            body.text = body.text.Replace(token, space);
            PlaceInlineIcon(index, space.Length);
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

        public void Tick(float playbackTime)
        {
            for (var i = 0; i < meterBars.Length; i++)
            {
                var size = meterBars[i].rectTransform.sizeDelta;
                size.y = 6f * Mathf.Lerp(.3f, 1f,
                    .5f + .5f * Mathf.Sin(playbackTime * (9f + 2.3f * i) + i * 1.7f));
                meterBars[i].rectTransform.sizeDelta = size;
            }

            for (var i = 0; i < waveform.Length; i++)
            {
                var env = 1f - Mathf.Abs(i - 6) / 7f;
                var size = waveform[i].rectTransform.sizeDelta;
                size.y = 24f * env * Mathf.Lerp(.35f, 1f,
                    .5f + .5f * Mathf.Sin(playbackTime * (7f + 1.9f * (i % 5)) + i * 1.3f));
                waveform[i].rectTransform.sizeDelta = size;
            }
        }

        public void Clear()
        {
            header.text = string.Empty;
            headerPlain = string.Empty;
            body.text = string.Empty;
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
