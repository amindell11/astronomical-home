using System;
using Objectives;
using Objectives.Presentation;
using Substrate.Services.Objectives;
using UnityEngine;
using UnityEngine.UI;
using UI.Objectives;
using UI.Projection;
using UI.Prompts;

namespace UI.PlayerState
{
    public sealed class ObjectiveStatusReadout : MonoBehaviour
    {
        private const float BannerSeconds = 2.05f;
        private const float BannerFadeIn = .22f;
        private const float BannerFadeOut = .45f;
        private const float PausedSpottedOpacity = .25f;
        private const float SpotBarWidth = 160f;
        private const float BannerAnchorY = .5f;
        private const float CloseUpAnchorY = .74f;
        private const float AnchorGlideSeconds = BannerFadeIn;
        // Exceeds RectTransform's 1e-5 equality deadband so the final snap always lands.
        private const float AnchorSnapEpsilon = 1e-4f;
        private static readonly Color SpottedRed = new(1f, .25f, .2f);
        private static readonly Color32 DockKeyFill = new(255, 210, 122, 255);
        private const float CalloutPadding = 12f;
        private const float CalloutIconWidth = 26f;

        private enum Banner { None, Opening, Spotted, Coming }

        private Text announcement;
        private KeyPrompt actionPrompt;
        private RectTransform callout;
        private Image calloutIcon;
        private Text calloutTitle;
        private Text calloutSubtitle;
        private ObjectiveCallKind shownCall;
        private Sprite relayIcon;
        private Sprite exitIcon;
        private Color exitColour;
        private IObjectiveService objectives;
        private ObjectiveTracker announcedTracker;
        private ObjectiveType announcedState;
        private Transform announcedTarget;
        private Image spotBar;
        private Func<bool> isCloseUp;
        private Func<bool> holdOpeningObjective;
        private float anchorY = BannerAnchorY;
        private float anchorFrom = BannerAnchorY;
        private float anchorTo = BannerAnchorY;
        private float anchorGlideAt = float.NegativeInfinity;
        private Banner banner;
        private float bannerAt;
        private float spottedOpacity = 1f;
        private ObjectiveTracker huntTracker;
        private HuntReading lastHunt;

        public event Action ObjectiveBannerShown;
        public event Action HuntAlarmShown;
        public event Action RepairObjectiveShown;
        public event Action<bool> DockPromptVisibilityChanged;

        public static ObjectiveStatusReadout Create(Transform parent, Font labelFont, Font headingFont,
            Font keyFont, Material textMaterial, CanopyProjection projection = null, Func<bool> isVisible = null,
            Func<bool> isCloseUp = null, Func<bool> holdOpeningObjective = null,
            Sprite relayIcon = null, Sprite exitIcon = null, Color? exitColour = null)
        {
            var go = new GameObject("ObjectiveStatusReadout", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            go.layer = parent.gameObject.layer;
            var calloutObject = new GameObject("Objective callout", typeof(RectTransform));
            calloutObject.layer = go.layer;
            var callout = (RectTransform)calloutObject.transform;
            callout.SetParent(go.transform, false);
            callout.anchorMin = callout.anchorMax = callout.pivot = new Vector2(0f, 1f);
            callout.anchoredPosition = new Vector2(23f, -37f);
            callout.sizeDelta = new Vector2(0f, 42f);
            var calloutIcon = CreateImage(callout, "Objective icon", new Vector2(18f, 18f), Color.white);
            calloutIcon.rectTransform.anchorMin = calloutIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            calloutIcon.rectTransform.pivot = new Vector2(0f, .5f);
            calloutIcon.rectTransform.anchoredPosition = new Vector2(CalloutPadding, -21f);
            calloutIcon.preserveAspect = true;
            calloutIcon.enabled = false;
            var calloutTitle = CreateText(callout, "Objective title", labelFont, textMaterial, 22, -21f, new Vector2(0f, 32f));
            calloutTitle.rectTransform.anchorMin = calloutTitle.rectTransform.anchorMax = new Vector2(0f, 1f);
            calloutTitle.rectTransform.pivot = new Vector2(0f, .5f);
            calloutTitle.rectTransform.anchoredPosition = new Vector2(CalloutPadding, -21f);
            calloutTitle.alignment = TextAnchor.MiddleLeft;
            calloutTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            calloutTitle.verticalOverflow = VerticalWrapMode.Overflow;
            calloutTitle.text = string.Empty;
            var calloutSubtitle = CreateText(callout, "Objective subtitle", labelFont, textMaterial, 13, -38f,
                new Vector2(0f, 20f));
            calloutSubtitle.rectTransform.anchorMin = calloutSubtitle.rectTransform.anchorMax = new Vector2(0f, 1f);
            calloutSubtitle.rectTransform.pivot = new Vector2(0f, 1f);
            calloutSubtitle.rectTransform.anchoredPosition = new Vector2(CalloutPadding, -38f);
            calloutSubtitle.alignment = TextAnchor.UpperLeft;
            calloutSubtitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            calloutSubtitle.verticalOverflow = VerticalWrapMode.Overflow;
            calloutSubtitle.color = new Color(1f, 1f, 1f, .82f);
            calloutSubtitle.text = string.Empty;
            calloutSubtitle.enabled = false;
            callout.gameObject.SetActive(false);
            var actionPrompt = KeyPrompt.Create(go.transform, keyFont, labelFont, textMaterial, string.Empty, string.Empty,
                keyFill: DockKeyFill);
            actionPrompt.gameObject.SetActive(false);
            var announcement = CreateText(go.transform, "Extraction announcement", headingFont, textMaterial, 13, 0f,
                new Vector2(420f, 28f));
            announcement.rectTransform.anchorMin = announcement.rectTransform.anchorMax = new Vector2(.5f, .5f);
            announcement.rectTransform.pivot = new Vector2(.5f, .5f);
            announcement.alignment = TextAnchor.MiddleCenter;
            var spotBar = CreateImage(announcement.transform, "Spotted bar", new Vector2(SpotBarWidth, 2f), SpottedRed);
            spotBar.rectTransform.anchorMin = spotBar.rectTransform.anchorMax = new Vector2(.5f, 0f);
            spotBar.rectTransform.pivot = new Vector2(.5f, 1f);
            spotBar.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            spotBar.enabled = false;
            InstrumentAppear.Attach(announcement.gameObject, projection,
                () => announcement.enabled && announcement.color.a > 0f && (isVisible?.Invoke() ?? true));
            var readout = go.AddComponent<ObjectiveStatusReadout>();
            readout.announcement = announcement;
            readout.spotBar = spotBar;
            readout.isCloseUp = isCloseUp;
            readout.holdOpeningObjective = holdOpeningObjective;
            readout.actionPrompt = actionPrompt;
            readout.callout = callout;
            readout.calloutIcon = calloutIcon;
            readout.calloutTitle = calloutTitle;
            readout.calloutSubtitle = calloutSubtitle;
            readout.relayIcon = relayIcon;
            readout.exitIcon = exitIcon;
            readout.exitColour = exitColour ?? new Color32(0xBF, 0xF4, 0xFF, 0xFF);
            return readout;
        }

        private static Text CreateText(Transform parent, string name, Font font, Material material, int size, float y, Vector2 bounds)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.gameObject.layer = parent.gameObject.layer;
            text.transform.SetParent(parent, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(.5f, 1f);
            text.rectTransform.pivot = new Vector2(.5f, 1f);
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.rectTransform.sizeDelta = bounds;
            text.font = font;
            text.material = material;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperCenter;
            text.raycastTarget = false;
            return text;
        }

        private static Image CreateImage(Transform parent, string name, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, 1f);
            image.rectTransform.pivot = new Vector2(.5f, 1f);
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void Awake() => enabled = false;

        public void Initialize(IObjectiveService objectives)
        {
            this.objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
            announcedTracker = null;
            huntTracker = null;
            banner = Banner.None;
            spottedOpacity = 1f;
            anchorY = anchorFrom = anchorTo = BannerAnchorY;
            anchorGlideAt = float.NegativeInfinity;
            shownCall = ObjectiveCallKind.None;
            enabled = true;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            var tracker = objectives.SpineTracker;
            var progress = tracker?.PhaseProgress;
            var relay = progress?.Relay ?? default;
            var guarded = progress?.GuardedSite ?? default;
            var guardedActive = guarded.Stage != GuardedSiteObjectiveStage.None;
            var state = objectives.SpineState;
            var target = objectives.SpineTarget;
            // A survive-state target is a lull beacon; extraction retargets without replaying its opening.
            var open = !guardedActive && relay.Stage == RelayObjectiveStage.None && target
                && (state is ObjectiveType.Survive or ObjectiveType.ExtractionChallenge);
            if (!open)
            {
                announcedTracker = null;
                if (banner == Banner.Opening) banner = Banner.None;
            }
            else if (tracker != announcedTracker || state != announcedState
                     || state == ObjectiveType.Survive && target != announcedTarget)
            {
                announcedTracker = tracker;
                announcedState = state.Value;
                announcedTarget = target;
                Show(Banner.Opening, state == ObjectiveType.Survive ? "MOD BEACON" : "EXTRACTION OPEN");
            }

            if (guardedActive || relay.Stage != RelayObjectiveStage.None)
                banner = Banner.None;
            ReadHunt(tracker, !guardedActive && relay.Stage == RelayObjectiveStage.None ? progress : null);
            var hunt = progress?.Hunt ?? HuntReading.None;
            var elapsed = Time.unscaledTime - bannerAt;
            var spotted = banner == Banner.Spotted;
            var held = spotted || banner == Banner.Coming && hunt == HuntReading.Coming;
            var stopped = Time.timeScale == 0f;
            spottedOpacity = Mathf.MoveTowards(spottedOpacity, stopped ? PausedSpottedOpacity : 1f,
                Time.unscaledDeltaTime * (1f - PausedSpottedOpacity) / (stopped ? BannerFadeOut : BannerFadeIn));
            announcement.enabled = held || banner != Banner.None && elapsed < BannerSeconds;
            var tint = spotted ? SpottedRed : Color.white;
            tint.a = Mathf.Clamp01(held
                ? elapsed / BannerFadeIn
                : Mathf.Min(elapsed / BannerFadeIn, (BannerSeconds - elapsed) / BannerFadeOut));
            if (spotted)
                tint.a *= spottedOpacity;
            announcement.color = tint;
            var showBar = spotted && progress.HasValue;
            spotBar.enabled = showBar;
            if (showBar)
            {
                spotBar.rectTransform.sizeDelta = new Vector2(
                    SpotBarWidth * Mathf.Clamp01(progress.Value.SpottedFill), 2f);
                var barTint = SpottedRed;
                barTint.a = spottedOpacity;
                spotBar.color = barTint;
            }
            PlaceAnnouncement();

            var prompt = tracker?.CurrentPrompt;
            ShowActionPrompt(prompt);
            if (tracker == null)
            {
                NoteCall(ObjectiveCallKind.None);
                HideCallout();
                return;
            }

            if (guarded.Stage == GuardedSiteObjectiveStage.Approach && progress is { } guardedPhase)
            {
                NoteCall(ObjectiveCallKind.None);
                ShowCallout($"BREAK THE BASTION DEFENSES · {guardedPhase.Index}/{guardedPhase.Count}",
                    "DESTROY THE SHIELD PYLONS", exitIcon, ObjectiveMarkers.EliteColour);
                return;
            }

            if (guarded.Stage == GuardedSiteObjectiveStage.Elite)
            {
                NoteCall(ObjectiveCallKind.None);
                ShowCallout("DEFEAT THE BASTION ELITE", string.Empty, exitIcon, ObjectiveMarkers.EliteColour);
                return;
            }

            if (relay.Stage == RelayObjectiveStage.Repair)
            {
                NoteCall(ObjectiveCallKind.None);
                var subtitle = relay.Inside
                    ? $"ELLIS REPAIRING RELAY · {Mathf.FloorToInt(relay.Fill * 100f)}%"
                    : relay.Fill > 0f ? "REPAIR PAUSED · RETURN TO RELAY" : "ENTER RELAY RANGE";
                ShowCallout($"RESTORE POWER TO THE JUMP GATE · {relay.Completed}/2", subtitle, relayIcon,
                    ObjectiveMarkers.RelayColour);
                return;
            }

            if (relay.Stage == RelayObjectiveStage.ApproachGate)
            {
                NoteCall(ObjectiveCallKind.None);
                ShowCallout("GET TO THE JUMP GATE", null, exitIcon, exitColour);
                return;
            }

            if (relay.Stage == RelayObjectiveStage.Elite)
            {
                NoteCall(ObjectiveCallKind.None);
                ShowCallout("DEFEAT THE SHOAL ELITE", null, exitIcon, ObjectiveMarkers.EliteColour);
                return;
            }

            var phase = tracker.CurrentState is ObjectiveType.Survive or ObjectiveType.ExtractionChallenge
                ? progress : null;

            if (phase is { ExtractionOpen: true } || (phase == null && state == ObjectiveType.ExtractionChallenge))
            {
                NoteCall(ObjectiveCallKind.None);
                var status = tracker.CurrentStatusLine;
                var subtitle = !prompt.HasValue && !string.IsNullOrWhiteSpace(status)
                    && !string.Equals(status, "EXTRACTION OPEN", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(status, "ACTIVATE THE JUMP GATE", StringComparison.OrdinalIgnoreCase)
                    ? status.ToUpperInvariant() : null;
                ShowCallout("ACTIVATE THE JUMP GATE", subtitle, exitIcon, exitColour);
                return;
            }

            if (phase is { ExtractionOpen: false, Hunt: HuntReading.Held })
            {
                NoteCall(ObjectiveCallKind.None);
                if (holdOpeningObjective?.Invoke() == true || prompt.HasValue)
                {
                    HideCallout();
                    return;
                }

                var mod = FirstFind(FindOffer.Upgrade);
                ShowCallout("FLY TO THE MOD STATION", null, mod?.Icon, mod?.Colour ?? Color.white);
                return;
            }

            if (phase is { Caption: PhaseCaption.ClearHostiles })
            {
                NoteCall(ObjectiveCallKind.None);
                ShowCallout("CLEAR HOSTILES", null, null, Color.white);
                return;
            }

            if (phase != null)
            {
                var call = ObjectiveCall.Of(objectives);
                if (call == ObjectiveCallKind.Repair)
                {
                    NoteCall(ObjectiveCallKind.Repair);
                    var repair = FirstFind(FindOffer.Repair);
                    ShowCallout("HULL LOW · FLY TO REPAIR STATION", null, repair?.Icon, repair?.Colour ?? Color.white);
                }
                else if (call == ObjectiveCallKind.Upgrades)
                {
                    NoteCall(ObjectiveCallKind.Upgrades);
                    var mod = FirstFind(FindOffer.Upgrade);
                    ShowCallout("COLLECT UPGRADES", null, mod?.Icon, mod?.Colour ?? Color.white);
                }
                else
                {
                    NoteCall(ObjectiveCallKind.None);
                    HideCallout();
                }

                return;
            }

            NoteCall(ObjectiveCallKind.None);
            var line = tracker.CurrentStatusLine;
            if (!string.IsNullOrWhiteSpace(line))
                ShowCallout(line.ToUpperInvariant(), null, null, Color.white);
            else
                HideCallout();
        }

        private void PlaceAnnouncement()
        {
            var target = isCloseUp?.Invoke() == true ? CloseUpAnchorY : BannerAnchorY;
            if (target != anchorTo)
            {
                anchorFrom = anchorY;
                anchorTo = target;
                anchorGlideAt = Time.unscaledTime;
            }

            var elapsed = Time.unscaledTime - anchorGlideAt;
            anchorY = elapsed >= AnchorGlideSeconds
                ? anchorTo
                : Mathf.Lerp(anchorFrom, anchorTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / AnchorGlideSeconds)));
            if (Mathf.Abs(anchorY - anchorTo) < AnchorSnapEpsilon) anchorY = anchorTo;
            var anchor = new Vector2(.5f, anchorY);
            var rect = announcement.rectTransform;
            if (rect.anchorMin.y == anchor.y && rect.anchorMax.y == anchor.y) return;
            rect.anchorMin = rect.anchorMax = anchor;
        }

        private void Show(Banner shown, string text)
        {
            banner = shown;
            bannerAt = Time.unscaledTime;
            announcement.text = text;
            if (shown == Banner.Opening) ObjectiveBannerShown?.Invoke();
            else if (shown is Banner.Spotted or Banner.Coming) HuntAlarmShown?.Invoke();
        }

        // Fades when that tracker's gap ends, not when the tracker changes.
        private void ReadHunt(ObjectiveTracker tracker, SectorPhaseProgress? progress)
        {
            var hunt = progress?.Hunt ?? HuntReading.None;
            var previous = tracker == huntTracker ? lastHunt : HuntReading.None;
            huntTracker = tracker;
            lastHunt = hunt;
            if (banner == Banner.Spotted && hunt != HuntReading.Spotted) banner = Banner.None;
            // Already shown, so the fade-out clock starts after its fade-in.
            if (banner == Banner.Coming && hunt != HuntReading.Coming && previous == HuntReading.Coming)
                bannerAt = Time.unscaledTime - BannerFadeIn;
            if (hunt == previous) return;
            if (hunt == HuntReading.Spotted) Show(Banner.Spotted, "SPOTTED");
            else if (hunt == HuntReading.Coming) Show(Banner.Coming, "ENEMIES INCOMING");
        }

        private void ShowActionPrompt(InteractionPrompt? prompt)
        {
            if (prompt is { } action) actionPrompt.Set(action.Key, action.Action);
            if (actionPrompt.gameObject.activeSelf == prompt.HasValue) return;
            actionPrompt.gameObject.SetActive(prompt.HasValue);
            DockPromptVisibilityChanged?.Invoke(prompt.HasValue);
        }

        private void ShowCallout(string title, string subtitle, Sprite icon, Color color)
        {
            var normalizedSubtitle = subtitle ?? string.Empty;
            var hasIcon = (bool)icon;
            if (callout.gameObject.activeSelf
                && calloutTitle.text == title
                && calloutSubtitle.text == normalizedSubtitle
                && calloutIcon.enabled == hasIcon
                && calloutIcon.sprite == icon
                && (!hasIcon || calloutIcon.color == color))
                return;

            callout.gameObject.SetActive(true);
            calloutIcon.sprite = icon;
            calloutIcon.color = color;
            calloutIcon.enabled = hasIcon;
            var inset = hasIcon ? CalloutIconWidth : 0f;
            calloutTitle.text = title;
            calloutTitle.rectTransform.anchoredPosition = new Vector2(CalloutPadding + inset, -21f);
            calloutTitle.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(calloutTitle.preferredWidth), 32f);
            var width = calloutTitle.rectTransform.sizeDelta.x;
            if (normalizedSubtitle.Length == 0)
            {
                calloutSubtitle.enabled = false;
                calloutSubtitle.text = string.Empty;
            }
            else
            {
                calloutSubtitle.enabled = true;
                calloutSubtitle.text = normalizedSubtitle;
                calloutSubtitle.rectTransform.anchoredPosition = new Vector2(CalloutPadding + inset, -38f);
                calloutSubtitle.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(calloutSubtitle.preferredWidth), 20f);
                width = Mathf.Max(width, calloutSubtitle.rectTransform.sizeDelta.x);
            }

            callout.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width + 2f * CalloutPadding + inset);
        }

        private void HideCallout()
        {
            callout.gameObject.SetActive(false);
            calloutTitle.text = string.Empty;
            calloutSubtitle.text = string.Empty;
            calloutSubtitle.enabled = false;
            calloutIcon.enabled = false;
        }

        private void NoteCall(ObjectiveCallKind call)
        {
            if (call == shownCall) return;
            shownCall = call;
            if (call == ObjectiveCallKind.Repair) RepairObjectiveShown?.Invoke();
        }

        private FindMarker FirstFind(FindOffer offer)
        {
            var finds = objectives.Finds;
            for (var i = 0; i < finds.Count; i++)
                if (finds[i].Offer == offer) return finds[i];
            return null;
        }
    }
}
