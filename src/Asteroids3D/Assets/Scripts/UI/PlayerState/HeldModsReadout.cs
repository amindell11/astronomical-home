using System;
using System.Collections;
using System.Collections.Generic;
using Loot;
using Ships.Mods;
using UI.Projection;
using UI.Screens;
using UI.Screens.Windows;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>
    /// Observes <see cref="IHeldMods.Changed"/> to keep the bottom-right badge rows current.
    /// Picking a mod flies its badge in, and hovering a badge opens the mod's effect card.
    /// </summary>
    public sealed class HeldModsReadout : MonoBehaviour
    {
        private const float BadgeSize = 22f;
        private const float CountWidth = 20f;
        private const float Gap = 5f;
        private const float RowWidth = 250f;
        private const float StartScale = 3f;
        private const float FlightSeconds = .55f;
        private const float LandSeconds = .25f;
        private const float LandScale = 1.35f;
        private const float GhostStartAlpha = .6f;
        private const float GhostAlphaSpan = .3f;
        private static readonly Color Ink = new(.953f, .949f, .875f);
        private static readonly Color ShipInk = new(.56f, .83f, .67f);
        private static readonly Color Backing = new(.043f, .078f, .149f, .65f);
        private const float CardWidth = 200f;
        private const float CardInset = 7f;
        private const float EffectTop = 22f;

        private readonly List<GameObject> badges = new();
        private readonly Dictionary<LullMod, GameObject> byMod = new();
        private Font font;
        private Material material;
        private IHeldMods mods;
        private RectTransform canvas;
        private GameObject ghost;
        private CanvasGroup ghostFade;
        private RectTransform card;
        private Text cardName;
        private Text cardEffect;

        public static HeldModsReadout Create(Transform parent, Font font, Material material,
            CanopyProjection projection, Func<bool> isVisible)
        {
            if (isVisible == null) throw new ArgumentNullException(nameof(isVisible));

            var go = new GameObject("HeldModsReadout", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-15f, 15f);
            rect.sizeDelta = new Vector2(RowWidth, BadgeSize);
            var readout = go.AddComponent<HeldModsReadout>();
            readout.font = font;
            readout.material = material;
            // Flight input reads devices, not uGUI, so hovering badges never eats aim or fire.
            InstrumentAppear.Attach(go, projection, isVisible).TakePointer();
            readout.BuildCard();
            return readout;
        }

        private void Awake() => canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;

        public void Initialize(IHeldMods source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (mods != null) mods.Changed -= Refresh;
            mods = source;
            mods.Changed += Refresh;
            Refresh();
        }

        public IEnumerator Arrive(LullMod mod, Vector2 from, Func<float> clock = null)
        {
            // A pick stops the scaled clock.
            clock ??= () => Time.unscaledTime;
            if (!byMod.TryGetValue(mod, out var badge))
                throw new InvalidOperationException($"No badge is held for {mod.DisplayName}.");

            var goal = CentreInCanvas((RectTransform)badge.transform);
            ghost = Ghost(mod, from);
            var start = ghost.transform.localPosition;
            badge.SetActive(false);

            var began = clock();
            while (clock() - began < FlightSeconds)
            {
                if (!InFlight(mod, badge)) yield break;
                var t = Mathf.Clamp01((clock() - began) / FlightSeconds);
                var eased = Mathf.SmoothStep(0f, 1f, t);
                ghost.transform.localScale = Vector3.one * Mathf.Lerp(StartScale, 1f, eased);
                ghost.transform.localPosition = Vector3.Lerp(start, goal, eased);
                ghostFade.alpha = Mathf.Lerp(GhostStartAlpha, 1f, Mathf.Clamp01(t / GhostAlphaSpan));
                yield return null;
            }

            if (!InFlight(mod, badge)) yield break;
            DismissGhost();
            badge.SetActive(true);
            var landed = clock();
            while (clock() - landed < LandSeconds)
            {
                if (!Showing(mod, badge)) yield break;
                var u = Mathf.Clamp01((clock() - landed) / LandSeconds);
                badge.transform.localScale = Vector3.one * Mathf.Lerp(LandScale, 1f, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }

            if (Showing(mod, badge)) badge.transform.localScale = Vector3.one;
        }

        private void OnDestroy()
        {
            if (mods != null) mods.Changed -= Refresh;
            DismissGhost();
        }

        private void Refresh()
        {
            foreach (var badge in badges)
            {
                // Destroy is deferred, so a stale badge would still match a same-frame lookup.
                badge.SetActive(false);
                Destroy(badge);
            }
            badges.Clear();
            byMod.Clear();
            HideCard();

            var items = mods.All();
            var y = 0f;
            var rowStart = 0;
            while (rowStart < items.Count)
            {
                var rowWidth = ItemWidth(items[rowStart]);
                var rowEnd = rowStart + 1;
                for (; rowEnd < items.Count; rowEnd++)
                {
                    var widthWithNext = rowWidth + Gap + ItemWidth(items[rowEnd]);
                    if (widthWithNext > RowWidth) break;
                    rowWidth = widthWithNext;
                }

                var x = RowWidth - rowWidth;
                for (var i = rowStart; i < rowEnd; i++)
                {
                    var held = items[i];
                    var badge = Badge(held, new Vector2(x, y));
                    badges.Add(badge);
                    byMod[held.Mod] = badge;
                    x += ItemWidth(held) + Gap;
                }

                rowStart = rowEnd;
                y += BadgeSize + Gap;
            }
        }

        private static float ItemWidth(HeldMod held) => BadgeSize + (held.Count > 1 ? CountWidth : 0f);

        private GameObject Badge(HeldMod held, Vector2 at)
        {
            var rect = BadgeVisual(held.Mod, transform, receivePointer: true);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = at;

            var hover = rect.gameObject.AddComponent<EventTrigger>();
            Hover(hover, EventTriggerType.PointerEnter, () => ShowCard(held, rect));
            Hover(hover, EventTriggerType.PointerExit, HideCard);

            if (held.Count <= 1) return rect.gameObject;
            var count = Lettering(rect, "Count", $"×{held.Count}", Ink, TextAnchor.MiddleLeft).rectTransform;
            count.anchorMin = count.anchorMax = count.pivot = new Vector2(0f, .5f);
            count.anchoredPosition = new Vector2(BadgeSize, 0f);
            count.sizeDelta = new Vector2(CountWidth, BadgeSize);
            return rect.gameObject;
        }

        private RectTransform BadgeVisual(LullMod mod, Transform parent, bool receivePointer)
        {
            var rect = Nest(mod.DisplayName, parent);
            rect.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            var ink = mod as ShipMod ? ShipInk : Ink;
            var backing = Paint(rect, "Backing", Backing);
            backing.raycastTarget = receivePointer;
            Fill(backing.rectTransform);
            Edge(rect, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), ink);
            Edge(rect, "Bottom", Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 1f), ink);
            Edge(rect, "Left", Vector2.zero, new Vector2(0f, 1f), new Vector2(1f, 0f), ink);
            Edge(rect, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0f), ink);
            if (mod.Icon)
            {
                var icon = Paint(rect, "Icon", ink);
                icon.sprite = mod.Icon;
                icon.preserveAspect = true;
                Fill(icon.rectTransform, 3f);
            }
            else
                Fill(Lettering(rect, "Initials", Initials(mod.DisplayName), ink, TextAnchor.MiddleCenter).rectTransform);
            return rect;
        }

        private GameObject Ghost(LullMod mod, Vector2 from)
        {
            var rect = BadgeVisual(mod, canvas, receivePointer: false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.localPosition = Rect.NormalizedToPoint(canvas.rect, from);
            rect.localScale = Vector3.one * StartScale;
            ghostFade = rect.gameObject.AddComponent<CanvasGroup>();
            ghostFade.alpha = GhostStartAlpha;
            ghostFade.blocksRaycasts = false;
            ghostFade.interactable = false;
            rect.SetAsLastSibling();
            return rect.gameObject;
        }

        private Vector3 CentreInCanvas(RectTransform rect)
        {
            var local = canvas.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            return new Vector3(local.x, local.y, 0f);
        }

        private bool InFlight(LullMod mod, GameObject badge)
        {
            if (ghost && Showing(mod, badge)) return true;
            DismissGhost();
            return false;
        }

        private bool Showing(LullMod mod, GameObject badge) =>
            this && badge && byMod.TryGetValue(mod, out var current) && current == badge;

        private void DismissGhost()
        {
            if (ghost) Destroy(ghost);
            ghost = null;
            ghostFade = null;
        }

        private static void Hover(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void BuildCard()
        {
            card = Nest("ModCard", transform);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
            Fill(Paint(card, "Backing", Backing).rectTransform);
            Fill(WindowKit.Shape(ScreenKit.Box(card, "Frame", 0f, 0f, 0f, 0f), Ink, 0f, 1f).rectTransform);
            var width = CardWidth - 2f * CardInset;
            cardName = WindowKit.Label(card, "Name", "", CardInset, 5f, width, 14f, 11, Ink, font);
            cardName.material = material;
            cardEffect = ScreenKit.Label(ScreenKit.Box(card, "Effect", CardInset, EffectTop, width, 0f), "", 9,
                WindowKit.Dim, font, TextAnchor.UpperLeft);
            cardEffect.material = material;
            cardEffect.horizontalOverflow = HorizontalWrapMode.Wrap;
            HideCard();
        }

        private void ShowCard(HeldMod held, RectTransform badge)
        {
            cardName.text = held.Mod.DisplayName;
            cardEffect.text = held.Mod.Effect;
            var effectHeight = cardEffect.preferredHeight;
            cardEffect.rectTransform.sizeDelta = new Vector2(cardEffect.rectTransform.sizeDelta.x, effectHeight);
            card.sizeDelta = new Vector2(CardWidth, EffectTop + effectHeight + CardInset);
            card.anchoredPosition = new Vector2(Mathf.Clamp(badge.anchoredPosition.x, 0f, RowWidth - CardWidth),
                badge.anchoredPosition.y + BadgeSize + Gap);
            card.SetAsLastSibling();
            card.gameObject.SetActive(true);
        }

        private void HideCard() => card.gameObject.SetActive(false);

        private RectTransform Nest(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private Image Paint(Transform parent, string name, Color color)
        {
            var image = Nest(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Lettering(Transform parent, string name, string value, Color color, TextAnchor align)
        {
            var text = Nest(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.material = material;
            text.fontSize = 9;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static void Fill(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        private void Edge(RectTransform box, string name, Vector2 min, Vector2 max, Vector2 size, Color ink)
        {
            var rect = Paint(box, name, ink).rectTransform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = (min + max) * .5f;
            rect.sizeDelta = size;
        }

        internal static string Initials(string name)
        {
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var initials = words.Length > 1
                ? $"{words[0][0]}{words[1][0]}"
                : words[0].Substring(0, Math.Min(2, words[0].Length));
            return initials.ToUpperInvariant();
        }
    }
}
