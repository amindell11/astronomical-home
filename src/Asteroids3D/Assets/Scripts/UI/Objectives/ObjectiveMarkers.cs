using System;
using Objectives;
using Objectives.Presentation;
using Substrate;
using Substrate.Services.Objectives;
using UnityEngine;
using UnityEngine.UI;
using UI.Projection;

namespace UI.Objectives
{
    public sealed class ObjectiveMarkers : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private float pulseSpeed = 4f;
        [SerializeField] private float pulseScale = .15f;
        [SerializeField] private Color baseColor = Color.yellow;
        [SerializeField] private float expiryBlinkRate = 4f;
        [SerializeField] private Sprite exitIcon;
        [SerializeField] private Sprite lullIcon;
        [SerializeField] private Color exitColour = new Color32(0xBF, 0xF4, 0xFF, 0xFF);
        [SerializeField] private Color lullColour = new Color32(0xE0, 0xA6, 0xFF, 0xFF);

        internal Sprite ExitIcon => exitIcon;
        internal Sprite LullIcon => lullIcon;
        internal Color ExitColour => exitColour;

        private const float ScreenIconSize = 22f;
        private const float MapIconSize = 13.75f;
        private const int AreaRingSegments = 96;
        internal static readonly Color SiteColour = new Color32(0x7D, 0xFF, 0xDB, 0xFF);
        internal static readonly Color ThreatColour = new Color32(0xFF, 0x89, 0x6F, 0xFF);

        private readonly Vector3[] corners = new Vector3[4];
        private IObjectiveService objectives;
        private RectTransform minimapRect;
        private Camera minimapCamera;
        private Camera worldCamera;
        private Canvas canvas;
        private Image screenBerth;
        private Image minimapBerth;
        private Image secondaryScreen;
        private Image secondaryMap;
        private NavTab screenTab;
        private NavTab mapTab;
        private NavTab secondaryScreenTab;
        private NavTab secondaryMapTab;
        private NavRing screenRing;
        private NavRing mapRing;
        private Graphic[] blinkParts;
        private LineRenderer areaRing;
        private Material areaRingMaterial;
        private Func<bool> isVisible;
        private Vector3 ringCenter;
        private float ringRadius;

        private void Awake() => enabled = false;

        public void Initialize(IObjectiveService source, Camera world, Camera map, RectTransform minimap, Canvas hud,
            CanopyProjection projection = null, Func<bool> isVisible = null, Material areaRingMaterial = null)
        {
            if (source == null || !world || !map || !minimap || !hud || !icon)
                throw new InvalidOperationException($"ObjectiveMarkers on '{name}' needs its objective source, cameras, minimap, canvas and icon.");
            if (!exitIcon || !lullIcon)
                throw new InvalidOperationException($"ObjectiveMarkers on '{name}' needs its exit and lull beacon sprites.");
            objectives = source;
            worldCamera = world;
            minimapCamera = map;
            minimapRect = minimap;
            canvas = hud;
            this.isVisible = isVisible;
            this.areaRingMaterial = areaRingMaterial;
            screenBerth = Beacon(hud.transform, "Extraction direction", ScreenIconSize, out screenTab);
            minimapBerth = Beacon(hud.transform, "Extraction minimap", MapIconSize, out mapTab);
            secondaryScreen = Beacon(hud.transform, "Secondary objective direction", ScreenIconSize, out secondaryScreenTab);
            secondaryMap = Beacon(hud.transform, "Secondary objective minimap", MapIconSize, out secondaryMapTab);
            screenRing = NavRing.Create(screenBerth.rectTransform, NavTab.LullReach);
            mapRing = NavRing.Create(minimapBerth.rectTransform, NavTab.LullReach);
            blinkParts = new Graphic[] { screenBerth, screenTab, screenRing, minimapBerth, mapTab, mapRing };
            InstrumentAppear.Attach(screenBerth.gameObject, projection,
                () => screenBerth.enabled && (isVisible?.Invoke() ?? true));
            InstrumentAppear.Attach(minimapBerth.gameObject, projection,
                () => minimapBerth.enabled && (isVisible?.Invoke() ?? true));
            InstrumentAppear.Attach(secondaryScreen.gameObject, projection,
                () => secondaryScreen.enabled && (isVisible?.Invoke() ?? true));
            InstrumentAppear.Attach(secondaryMap.gameObject, projection,
                () => secondaryMap.enabled && (isVisible?.Invoke() ?? true));
            icon.enabled = false;
            enabled = true;
        }

        private static Image Beacon(Transform hud, string name, float size, out NavTab tab)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.gameObject.layer = hud.gameObject.layer;
            image.transform.SetParent(hud, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            image.rectTransform.sizeDelta = Vector2.one * size;
            image.raycastTarget = false;
            image.enabled = false;
            tab = NavTab.Create(image.transform, name + " tab");
            tab.enabled = false;
            return image;
        }

        private void LateUpdate()
        {
            var state = objectives.SpineState;
            var target = objectives.SpineTarget;
            var phase = objectives.SpineTracker?.PhaseProgress;
            var cue = phase?.Cue ?? default;
            var cueTarget = cue.Active && cue.Target.HasValue;
            var normal = !cue.Active;
            var berth = cueTarget
                || normal && (state == ObjectiveType.ExtractionChallenge || state == ObjectiveType.Survive) && target;
            var generic = normal && (state == ObjectiveType.Explore || state == ObjectiveType.KeyAcquired) && target;
            var lull = normal && state == ObjectiveType.Survive;
            var sprite = cueTarget ? (cue.Kind == ObjectiveCueKind.Site ? lullIcon : exitIcon) : lull ? lullIcon : exitIcon;
            var colour = cueTarget ? CueColour(cue.Kind) : lull ? lullColour : exitColour;
            var reach = lull ? NavTab.LullReach : NavTab.ExitReach;
            ShowAreaRing(cue, colour);
            screenBerth.sprite = minimapBerth.sprite = sprite;
            var beaconPulse = berth && lull && ObjectiveCall.Of(objectives) == ObjectiveCallKind.Upgrades;
            var wave = beaconPulse ? Mathf.Sin(Time.time * pulseSpeed) : 0f;
            screenBerth.color = minimapBerth.color =
                beaconPulse ? Color.Lerp(colour, Color.white, wave * .5f + .5f) : colour;
            var scale = 1f + pulseScale * wave;
            screenBerth.rectTransform.localScale = minimapBerth.rectTransform.localScale = Vector3.one * scale;
            // The ring and tab sit under the berth icon; only the icon beats.
            screenRing.rectTransform.localScale = mapRing.rectTransform.localScale =
                screenTab.rectTransform.localScale = mapTab.rectTransform.localScale = Vector3.one / scale;
            screenBerth.enabled = minimapBerth.enabled = berth;
            if (!berth)
                screenTab.enabled = mapTab.enabled = false;
            screenRing.enabled = mapRing.enabled = berth;
            var progress = lull && target ? phase : null;
            screenRing.Fill = mapRing.Fill = cueTarget ? cue.Fill : progress?.BeaconFill;
            screenRing.color = mapRing.color = colour;
            var expiring = progress?.BeaconExpiring == true;
            var alpha = !expiring || Mathf.Repeat(Time.time * expiryBlinkRate, 1f) < .5f ? 1f : 0f;
            foreach (var part in blinkParts)
                part.canvasRenderer.SetAlpha(alpha);
            icon.enabled = generic;
            var secondary = cueTarget ? cue.SecondaryTarget : null;
            if (!secondary.HasValue || !berth)
            {
                secondaryScreen.enabled = secondaryMap.enabled = false;
                secondaryScreenTab.enabled = secondaryMapTab.enabled = false;
            }
            if (!berth && !generic) return;

            var position = cueTarget ? cue.Target.Value : target.position;
            var mapPoint = minimapCamera.WorldToViewportPoint(position);
            var mapOffset = new Vector2(mapPoint.x - .5f, mapPoint.y - .5f);
            if (generic)
            {
                icon.rectTransform.anchoredPosition = Vector2.Scale(Vector2.ClampMagnitude(mapOffset, .5f), minimapRect.rect.size);
                var pulse = Mathf.Sin(Time.time * pulseSpeed);
                icon.color = Color.Lerp(baseColor, Color.white, pulse * .5f + .5f);
                icon.rectTransform.localScale = Vector3.one * (1f + pulseScale * pulse);
            }
            if (!berth) return;

            var mapBounds = MapBounds(minimapRect, canvas, corners);
            PlaceBeacon(position, mapOffset, mapBounds, screenBerth, minimapBerth, screenTab, mapTab, reach, colour);
            screenRing.enabled = screenBerth.enabled;
            mapRing.enabled = minimapBerth.enabled;
            if (!secondary.HasValue) return;

            secondaryScreen.sprite = secondaryMap.sprite = sprite;
            secondaryScreen.color = secondaryMap.color = colour;
            secondaryScreen.enabled = secondaryMap.enabled = true;
            var secondaryPoint = minimapCamera.WorldToViewportPoint(secondary.Value);
            var secondaryOffset = new Vector2(secondaryPoint.x - .5f, secondaryPoint.y - .5f);
            PlaceBeacon(secondary.Value, secondaryOffset, mapBounds, secondaryScreen, secondaryMap,
                secondaryScreenTab, secondaryMapTab, reach, colour);
        }

        private void PlaceBeacon(Vector3 position, Vector2 mapOffset, Rect mapBounds, Image screen, Image map,
            NavTab edgeTab, NavTab minimapTab, float reach, Color colour)
        {
            var radius = Mathf.Min(mapBounds.width, mapBounds.height) * .5f;
            var offset = mapOffset * radius * 2f;
            var inset = MapIconSize * .5f + 1f;
            if (offset.magnitude > radius - inset)
            {
                var dir = offset.normalized;
                map.rectTransform.anchoredPosition =
                    mapBounds.center + dir * (radius - 1f - NavTab.Extent(MapIconSize, reach));
                minimapTab.Aim(Vector2.zero, dir, MapIconSize, reach, colour);
            }
            else
            {
                map.rectTransform.anchoredPosition = mapBounds.center + offset;
                minimapTab.enabled = false;
            }

            var projected = worldCamera.WorldToScreenPoint(position);
            screen.enabled = projected.z > 0f;
            var viewport = worldCamera.pixelRect;
            var offScreen = PinToScreenEdge(projected, viewport, canvas, mapBounds, out var canvasPosition);
            screen.rectTransform.anchoredPosition = canvasPosition;
            if (screen.enabled && offScreen)
                edgeTab.Aim(Vector2.zero, ((Vector2)projected - viewport.center).normalized,
                    ScreenIconSize, reach, colour);
            else
                edgeTab.enabled = false;
        }

        private Color CueColour(ObjectiveCueKind kind) => kind switch
        {
            ObjectiveCueKind.Site => SiteColour,
            ObjectiveCueKind.Threat => ThreatColour,
            ObjectiveCueKind.JumpGate => exitColour,
            _ => Color.white,
        };

        private void ShowAreaRing(ObjectiveCue cue, Color colour)
        {
            var show = cue.Active && cue.Target.HasValue && cue.RingRadius > 0f && (isVisible?.Invoke() ?? true);
            if (!show)
            {
                if (areaRing) areaRing.enabled = false;
                return;
            }
            if (!areaRing)
            {
                if (!areaRingMaterial)
                    throw new InvalidOperationException($"ObjectiveMarkers on '{name}' needs the world ring material.");
                var root = new GameObject("Objective area radius");
                root.transform.SetParent(transform, false);
                areaRing = root.AddComponent<LineRenderer>();
                areaRing.sharedMaterial = areaRingMaterial;
                areaRing.useWorldSpace = true;
                areaRing.loop = true;
                areaRing.widthMultiplier = .24f;
                areaRing.positionCount = AreaRingSegments;
            }
            areaRing.enabled = true;
            colour.a = cue.RingActive ? .8f : .55f;
            areaRing.startColor = areaRing.endColor = colour;
            var center = cue.Target.Value;
            if (ringCenter == center && ringRadius == cue.RingRadius) return;
            ringCenter = center;
            ringRadius = cue.RingRadius;
            for (var i = 0; i < AreaRingSegments; i++)
            {
                var angle = i * Mathf.PI * 2f / AreaRingSegments;
                areaRing.SetPosition(i, ringCenter + ringRadius *
                    GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))));
            }
        }

        private void OnDisable()
        {
            if (areaRing) areaRing.enabled = false;
        }

        internal static Rect MapBounds(RectTransform minimap, Canvas canvas, Vector3[] corners)
        {
            minimap.GetWorldCorners(corners);
            var canvasRect = (RectTransform)canvas.transform;
            var lower = (Vector2)canvasRect.InverseTransformPoint(corners[0]) - canvasRect.rect.min;
            var upper = (Vector2)canvasRect.InverseTransformPoint(corners[2]) - canvasRect.rect.min;
            return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
        }

        internal static bool PinToScreenEdge(Vector2 projected, Rect viewport, Canvas canvas, Rect mapBounds,
            out Vector2 canvasPosition)
        {
            var padding = 40f * canvas.scaleFactor;
            var safe = Rect.MinMaxRect(viewport.xMin + padding, viewport.yMin + padding,
                viewport.xMax - padding, viewport.yMax - 70f * canvas.scaleFactor);
            var location = ClampToEdge(projected, viewport.center, safe);
            var offScreen = !safe.Contains(projected);
            if (offScreen && mapBounds.Contains(location / canvas.scaleFactor))
            {
                var canvasHeight = ((RectTransform)canvas.transform).rect.height;
                // Pushing below a bottom-edge minimap can put the pointer off-screen.
                location.y = mapBounds.center.y < canvasHeight * .5f
                    ? mapBounds.yMax * canvas.scaleFactor + padding
                    : mapBounds.yMin * canvas.scaleFactor - padding;
            }
            canvasPosition = location / canvas.scaleFactor;
            return offScreen;
        }

        internal static Vector2 ClampToEdge(Vector2 point, Vector2 center, Rect bounds)
        {
            var direction = point - center;
            var x = direction.x == 0f ? float.PositiveInfinity :
                ((direction.x > 0f ? bounds.xMax : bounds.xMin) - center.x) / direction.x;
            var y = direction.y == 0f ? float.PositiveInfinity :
                ((direction.y > 0f ? bounds.yMax : bounds.yMin) - center.y) / direction.y;
            return center + direction * Mathf.Min(1f, Mathf.Min(x, y));
        }
    }
}
