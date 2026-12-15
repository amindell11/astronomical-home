using System;
using Objectives;
using Objectives.Presentation;
using Substrate.Services.Objectives;
using UnityEngine;
using UnityEngine.UI;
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

        private enum Banner { None, Opening, Spotted, Coming }

        private Text label;
        private Text clock;
        private int clockSeconds = -1;
        private Text caption;
        private PhaseCaption? shownCaption;
        private Text objectiveLine;
        private ObjectiveCallKind shownLine;
        private Text announcement;
        private KeyPrompt keyPrompt;
        private RectTransform display;
        private Font labelFont;
        private Image[] segments = Array.Empty<Image>();
        private Image eliteDiamond;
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

        public static ObjectiveStatusReadout Create(Transform parent, Font labelFont, Font headingFont, Font timerFont,
            Font keyFont, Material textMaterial, CanopyProjection projection = null, Func<bool> isVisible = null,
            Func<bool> isCloseUp = null, Func<bool> holdOpeningObjective = null)
        {
            var go = new GameObject("ObjectiveStatusReadout", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            go.layer = parent.gameObject.layer;
            var displayObject = new GameObject("Phase display", typeof(RectTransform));
            displayObject.layer = go.layer;
            displayObject.transform.SetParent(go.transform, false);
            var display = (RectTransform)displayObject.transform;
            display.anchorMin = display.anchorMax = new Vector2(.5f, 1f);
            display.pivot = new Vector2(.5f, 1f);
            display.anchoredPosition = new Vector2(0f, -40f);
            display.sizeDelta = new Vector2(420f, 100f);
            var label = CreateText(display, "Label", labelFont, textMaterial, 18, 0f, new Vector2(420f, 28f));
            var clock = CreateText(display, "Phase clock", timerFont, textMaterial, 23, 0f, new Vector2(240f, 32f));
            var caption = CreateText(display, "Phase caption", labelFont, textMaterial, 5, -41f, new Vector2(420f, 24f));
            var objectiveLine = CreateText(display, "Objective line", labelFont, textMaterial, 5, -51f, new Vector2(420f, 24f));
            objectiveLine.enabled = false;
            var keyPrompt = KeyPrompt.Create(display, keyFont, labelFont, textMaterial, string.Empty, string.Empty);
            var keyPromptRect = (RectTransform)keyPrompt.transform;
            keyPromptRect.anchorMin = keyPromptRect.anchorMax = keyPromptRect.pivot = new Vector2(.5f, 1f);
            keyPrompt.gameObject.SetActive(false);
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
            readout.label = label;
            readout.clock = clock;
            readout.caption = caption;
            readout.objectiveLine = objectiveLine;
            readout.announcement = announcement;
            readout.spotBar = spotBar;
            readout.isCloseUp = isCloseUp;
            readout.holdOpeningObjective = holdOpeningObjective;
            readout.keyPrompt = keyPrompt;
            readout.display = display;
            readout.labelFont = labelFont;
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
            ShowLine(ObjectiveCallKind.None);
            enabled = true;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            var tracker = objectives.SpineTracker;
            var progress = tracker?.PhaseProgress;
            var relay = progress?.Relay ?? default;
            var guarded = progress.HasValue && progress.Value.GuardedSite.Stage != GuardedSiteObjectiveStage.None;
            var state = objectives.SpineState;
            var target = objectives.SpineTarget;
            // A survive-state target is a lull beacon; extraction retargets without replaying its opening.
            var open = !guarded && relay.Stage == RelayObjectiveStage.None && target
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

            if (guarded || relay.Stage != RelayObjectiveStage.None)
                banner = Banner.None;
            ReadHunt(tracker, !guarded && relay.Stage == RelayObjectiveStage.None ? progress : null);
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
            if (guarded)
            {
                ApplyGuardedSite(progress.Value);
                return;
            }
            if (relay.Stage is RelayObjectiveStage.Repair or RelayObjectiveStage.Elite)
            {
                ApplyRelay(relay, prompt);
                return;
            }
            if (progress.HasValue && tracker.CurrentState is ObjectiveType.Survive or ObjectiveType.ExtractionChallenge)
            {
                ApplyPhase(progress.Value, tracker.CurrentStatusLine, prompt);
                return;
            }

            clock.enabled = caption.enabled = false;
            ShowLine(ObjectiveCallKind.None);
            display.anchoredPosition = new Vector2(0f, -40f);
            foreach (var segment in segments) segment.enabled = false;
            if (eliteDiamond) eliteDiamond.enabled = false;
            label.fontSize = 18;
            label.font = labelFont;
            label.alignment = TextAnchor.UpperCenter;
            label.rectTransform.sizeDelta = new Vector2(420f, 28f);
            label.text = tracker?.CurrentStatusLine ?? string.Empty;
            ShowPrompt(prompt, label);
        }

        private void ApplyGuardedSite(SectorPhaseProgress phase)
        {
            PrepareSiteReadout();
            var stage = phase.GuardedSite.Stage;
            label.text = stage == GuardedSiteObjectiveStage.Elite
                ? "DEFEAT THE BASTION ELITE"
                : $"BREAK THE BASTION DEFENSES · {phase.Index}/{phase.Count}";
            caption.text = stage == GuardedSiteObjectiveStage.Approach ? "DESTROY THE SHIELD PYLONS" : string.Empty;
            caption.enabled = stage == GuardedSiteObjectiveStage.Approach;
            keyPrompt.gameObject.SetActive(false);
        }

        private void ApplyRelay(RelayObjectiveProgress relay, InteractionPrompt? prompt)
        {
            PrepareSiteReadout();

            var repairing = relay.Stage == RelayObjectiveStage.Repair;
            label.text = repairing
                ? $"RESTORE POWER TO THE JUMP GATE · {relay.Completed}/2"
                : "DEFEAT THE SHOAL ELITE";
            caption.text = relay.Inside
                ? $"ELLIS REPAIRING RELAY · {Mathf.FloorToInt(relay.Fill * 100f)}%"
                : relay.Fill > 0f ? "REPAIR PAUSED · RETURN TO RELAY" : "ENTER RELAY RANGE";
            caption.enabled = repairing;
            ShowPrompt(repairing ? prompt : null, objectiveLine);
            objectiveLine.enabled = false;
        }

        private void PrepareSiteReadout()
        {
            display.anchoredPosition = new Vector2(0f, -20f);
            clock.enabled = false;
            foreach (var segment in segments) segment.enabled = false;
            if (eliteDiamond) eliteDiamond.enabled = false;
            ShowLine(ObjectiveCallKind.None);

            label.enabled = true;
            label.fontSize = 10;
            shownCaption = null;
            caption.fontSize = 10;
            caption.rectTransform.anchoredPosition = new Vector2(0f, -20f);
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

        private void ShowLine(ObjectiveCallKind line)
        {
            if (line == shownLine) return;
            shownLine = line;
            objectiveLine.enabled = line != ObjectiveCallKind.None;
            objectiveLine.text = line switch
            {
                ObjectiveCallKind.Repair => "HULL LOW · FLY TO REPAIR STATION",
                ObjectiveCallKind.Upgrades => "COLLECT UPGRADES",
                _ => string.Empty,
            };
            if (line == ObjectiveCallKind.Repair) RepairObjectiveShown?.Invoke();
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

        private static string Clock(float secondsLeft)
        {
            var seconds = Mathf.CeilToInt(secondsLeft);
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        private void ShowPrompt(InteractionPrompt? prompt, Text replaced)
        {
            replaced.enabled = !prompt.HasValue;
            keyPrompt.gameObject.SetActive(prompt.HasValue);
            if (!prompt.HasValue) return;
            keyPrompt.Set(prompt.Value.Key, prompt.Value.Action);
            ((RectTransform)keyPrompt.transform).anchoredPosition = replaced.rectTransform.anchoredPosition;
        }

        private void ApplyPhase(SectorPhaseProgress phase, string instruction, InteractionPrompt? prompt)
        {
            display.anchoredPosition = new Vector2(0f, -20f);
            clock.enabled = !phase.ExtractionOpen && phase.Hunt != HuntReading.Held
                && phase.Caption is not (PhaseCaption.ClearHostiles or PhaseCaption.Extraction);
            var guided = phase.Hunt == HuntReading.Held;
            if (guided && (holdOpeningObjective?.Invoke() ?? false))
            {
                label.enabled = clock.enabled = false;
                foreach (var segment in segments) segment.enabled = false;
                if (eliteDiamond) eliteDiamond.enabled = false;
                ShowLine(ObjectiveCallKind.None);
                caption.fontSize = 10;
                caption.rectTransform.anchoredPosition = new Vector2(0f, -36f);
                if (prompt.HasValue) ShowPrompt(prompt, caption);
                else
                {
                    caption.enabled = false;
                    keyPrompt.gameObject.SetActive(false);
                }
                return;
            }

            label.enabled = phase.ExtractionOpen || guided;
            label.font = labelFont;
            label.fontSize = 10;
            label.alignment = TextAnchor.UpperCenter;
            label.rectTransform.sizeDelta = new Vector2(420f, 28f);
            label.text = guided ? "OBJECTIVE" : "EXTRACTION OPEN";
            var seconds = Mathf.CeilToInt(phase.SecondsLeft);
            if (seconds != clockSeconds)
            {
                clockSeconds = seconds;
                clock.text = Clock(phase.SecondsLeft);
            }
            if (phase.ExtractionOpen || phase.Hunt != HuntReading.None)
            {
                shownCaption = null;
                caption.text = phase.ExtractionOpen ? instruction : phase.Hunt switch
                {
                    HuntReading.Searching => "SEARCHING",
                    HuntReading.Spotted => "SPOTTED",
                    HuntReading.Coming => "INCOMING",
                    HuntReading.Held => "FLY TO THE MOD STATION",
                    _ => string.Empty,
                };
            }
            else if (phase.Caption != shownCaption)
            {
                shownCaption = phase.Caption;
                caption.text = phase.Caption switch
                {
                    PhaseCaption.NextWave => "NEXT WAVE",
                    PhaseCaption.Lull => "LULL",
                    PhaseCaption.EliteIn => "ELITE IN",
                    PhaseCaption.ClearHostiles => "CLEAR HOSTILES",
                    _ => "EXTRACTION",
                };
            }
            caption.fontSize = phase.ExtractionOpen || guided ? 10 : 5;
            caption.rectTransform.anchoredPosition = new Vector2(0f, phase.ExtractionOpen || guided ? -36f : -41f);
            ShowPrompt(phase.ExtractionOpen || guided ? prompt : null, caption);
            var call = ObjectiveCall.Of(objectives);
            ShowLine(call is ObjectiveCallKind.Repair or ObjectiveCallKind.Upgrades ? call : ObjectiveCallKind.None);

            if (segments.Length != phase.Count)
            {
                foreach (var segment in segments) Destroy(segment.gameObject);
                segments = new Image[phase.Count];
                for (var i = 0; i < segments.Length; i++)
                    segments[i] = CreateImage(display, $"Sector phase {i + 1}", Vector2.zero, Color.white);
            }

            if (!eliteDiamond)
            {
                eliteDiamond = CreateImage(display, "Elite diamond", new Vector2(6f, 6f), Color.white);
                eliteDiamond.rectTransform.pivot = new Vector2(.5f, .5f);
                eliteDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            var showDiamond = phase.Elite && !phase.ExtractionOpen;
            eliteDiamond.enabled = showDiamond;

            var x = -(24f + (phase.Count - 1) * 19.5f + (showDiamond ? 12f : 0f)) / 2f;
            for (var i = 0; i < segments.Length; i++)
            {
                var width = i == phase.Index ? 24f : 13.5f;
                var segment = segments[i];
                segment.enabled = !phase.ExtractionOpen;
                segment.rectTransform.sizeDelta = new Vector2(width, 1.5f);
                segment.rectTransform.anchoredPosition = new Vector2(x + width / 2f, -33f);
                segment.color = new Color(1f, 1f, 1f, i > phase.Index ? .32f : 1f);
                x += width + 6f;
            }
            eliteDiamond.rectTransform.anchoredPosition = new Vector2(x + 3f, -33.75f);
            eliteDiamond.color = new Color(1f, 1f, 1f, phase.Caption == PhaseCaption.EliteIn ? 1f : .32f);
        }
    }
}
