using System;
using System.Collections;
using System.Collections.Generic;
using Loot;
using Ships.Mods;
using UI.Placement;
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

        private readonly Dictionary<LullMod, GameObject> badges = new();
        private Font font;
        private Material material;
        private IHeldMods mods;
        private RectTransform canvas;
        private CanvasGroup ghost;
        private RectTransform card;
        private Text cardName;
        private Text cardEffect;

        public static HeldModsReadout Create(Transform parent, Font font, Material material,
            CanopyProjection projection, Func<bool> isVisible)
        {
            if (isVisible == null) throw new ArgumentNullException(nameof(isVisible));

            var rect = HudKit.Nest(parent, "HeldModsReadout");
            HudKit.Anchor(rect, new Vector2(1f, 0f));
            rect.anchoredPosition = new Vector2(-15f, 15f);
            rect.sizeDelta = new Vector2(RowWidth, BadgeSize);
            var readout = rect.gameObject.AddComponent<HeldModsReadout>();
            readout.font = font;
            readout.material = material;
            // Flight input reads devices, not uGUI, so hovering badges never eats aim or fire.
            InstrumentAppear.Attach(rect.gameObject, projection, isVisible).TakePointer();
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
            if (!badges.TryGetValue(mod, out var badge))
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
                ghost.alpha = Mathf.Lerp(GhostStartAlpha, 1f, Mathf.Clamp01(t / GhostAlphaSpan));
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
            foreach (var badge in badges.Values)
            {
                // Destroy is deferred, so a stale badge would still match a same-frame lookup.
                badge.SetActive(false);
                Destroy(badge);
            }
            badges.Clear();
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
                    badges.Add(held.Mod, Badge(held, new Vector2(x, y)));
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
            HudKit.Anchor(rect, Vector2.zero);
            rect.anchoredPosition = at;

            var hover = rect.gameObject.AddComponent<EventTrigger>();
            Hover(hover, EventTriggerType.PointerEnter, () => ShowCard(held, rect));
            Hover(hover, EventTriggerType.PointerExit, HideCard);

            if (held.Count <= 1) return rect.gameObject;
            var count = Lettering(rect, "Count", $"×{held.Count}", Ink, TextAnchor.MiddleLeft).rectTransform;
            HudKit.Anchor(count, new Vector2(0f, .5f));
            count.anchoredPosition = new Vector2(BadgeSize, 0f);
            count.sizeDelta = new Vector2(CountWidth, BadgeSize);
            return rect.gameObject;
        }

        private RectTransform BadgeVisual(LullMod mod, Transform parent, bool receivePointer)
        {
            var rect = HudKit.Nest(parent, mod.DisplayName);
            rect.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            var ink = mod as ShipMod ? ShipInk : Ink;
            var backing = HudKit.Fill(rect, "Backing", Backing);
            backing.raycastTarget = receivePointer;
            HudKit.Stretch(backing.rectTransform);
            Edge(rect, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), ink);
            Edge(rect, "Bottom", Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 1f), ink);
            Edge(rect, "Left", Vector2.zero, new Vector2(0f, 1f), new Vector2(1f, 0f), ink);
            Edge(rect, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0f), ink);
            if (mod.Icon)
            {
                var icon = HudKit.Fill(rect, "Icon", ink);
                icon.sprite = mod.Icon;
                icon.preserveAspect = true;
                HudKit.Stretch(icon.rectTransform, 3f);
            }
            else
                HudKit.Stretch(Lettering(rect, "Initials", Initials(mod.DisplayName), ink, TextAnchor.MiddleCenter).rectTransform);
            return rect;
        }

        private CanvasGroup Ghost(LullMod mod, Vector2 from)
        {
            var rect = BadgeVisual(mod, canvas, receivePointer: false);
            rect.localPosition = Rect.NormalizedToPoint(canvas.rect, from);
            rect.localScale = Vector3.one * StartScale;
            var fade = rect.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = GhostStartAlpha;
            fade.blocksRaycasts = fade.interactable = false;
            return fade;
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
            this && badge && badges.TryGetValue(mod, out var current) && current == badge;

        private void DismissGhost()
        {
            if (ghost) Destroy(ghost.gameObject);
            ghost = null;
        }

        private static void Hover(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void BuildCard()
        {
            card = HudKit.Nest(transform, "ModCard");
            HudKit.Anchor(card, Vector2.zero);
            HudKit.Stretch(HudKit.Fill(card, "Backing", Backing).rectTransform);
            HudKit.Stretch(WindowKit.Shape(ScreenKit.Box(card, "Frame", 0f, 0f, 0f, 0f), Ink, 0f, 1f).rectTransform);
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

        private Text Lettering(Transform parent, string name, string value, Color color, TextAnchor align)
        {
            var text = HudKit.Label(parent, name, font, material, 9, color, align);
            text.text = value;
            return text;
        }

        private static void Edge(RectTransform box, string name, Vector2 min, Vector2 max, Vector2 size, Color ink)
        {
            var rect = HudKit.Fill(box, name, ink).rectTransform;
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
