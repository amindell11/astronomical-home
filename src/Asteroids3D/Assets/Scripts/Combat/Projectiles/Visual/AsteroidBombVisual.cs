using System;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    /// <summary>Asteroid Bomb's fuse tell: an overload ring and halo hug the whole rock, throbbing faster and whiter until it blows.</summary>
    [RequireComponent(typeof(Grenade))]
    public sealed class AsteroidBombVisual : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Unlit transparent line material the overload ring and halo draw with. Required.")]
        [SerializeField] private Material lineMaterial;

        [Tooltip("Gap in world units between the rock's edge and the overload ring. Range 0-1.5; higher values float the ring farther off the rock.")]
        [SerializeField, Min(0f)] private float ringGap = 0.35f;

        [Tooltip("Overload ring width in world units. Range 0.05-0.6; higher values draw a heavier ring.")]
        [SerializeField, Min(0.01f)] private float ringWidth = 0.22f;

        [Tooltip("Glow halo width in world units, drawn just outside the ring. Range 0.2-2; higher values spread a wider glow.")]
        [SerializeField, Min(0.01f)] private float haloWidth = 0.75f;

        [Tooltip("Ring pulses per second as the fuse starts. Range 1-10; higher values throb faster from the moment the charge latches.")]
        [SerializeField, Min(0f)] private float startPulseRate = 3f;

        [Tooltip("Ring pulses per second as the fuse runs out. Range 4-30; higher values make the final instant a frantic strobe.")]
        [SerializeField, Min(0f)] private float endPulseRate = 16f;

        [Tooltip("Ring colour as the fuse starts.")]
        [SerializeField] private Color startColor = new Color(1f, 0.45f, 0.08f, 1f);

        [Tooltip("Ring colour as the fuse runs out.")]
        [SerializeField] private Color endColor = new Color(1f, 0.95f, 0.8f, 1f);

        [Tooltip("Halo alpha relative to the ring. Range 0-1; higher values glow brighter around the rock.")]
        [SerializeField, Range(0f, 1f)] private float haloAlpha = 0.45f;

        [Tooltip("Length in world units of the four warning ticks that flare outward from the ring as the fuse runs out. Range 0-3; zero hides the ticks.")]
        [SerializeField, Min(0f)] private float tickLength = 1.4f;

        [Tooltip("Straight edges used to draw the ring. Range 16-96; higher values make a rounder ring.")]
        [SerializeField, Min(8)] private int segments = 48;

        private const int TickCount = 4;

        private Grenade grenade;
        private LineRenderer ring;
        private LineRenderer halo;
        private readonly LineRenderer[] ticks = new LineRenderer[TickCount];
        private float phase;

        internal bool RingVisible => ring && ring.enabled;

        private void Awake()
        {
            if (!lineMaterial) throw new InvalidOperationException($"{nameof(AsteroidBombVisual)} on '{name}' needs its line material.");
            grenade = GetComponent<Grenade>();
            ring = CreateLine("AsteroidBombRing", true, segments);
            halo = CreateLine("AsteroidBombHalo", true, segments);
            for (var i = 0; i < TickCount; i++)
                ticks[i] = CreateLine("AsteroidBombTick", false, 2);
        }

        private LineRenderer CreateLine(string lineName, bool loop, int points)
        {
            var child = new GameObject(lineName);
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = points;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void OnDisable() => Hide();

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            // Presentation can be applied before Awake.
            if (!visible) Hide();
        }

        private void Hide()
        {
            phase = 0f;
            if (ring) ring.enabled = false;
            if (halo) halo.enabled = false;
            foreach (var tick in ticks)
                if (tick) tick.enabled = false;
        }

        private void LateUpdate()
        {
            if (!grenade.EmbeddedInRock)
            {
                if (ring.enabled) Hide();
                return;
            }
            var progress = grenade.RockFuseProgress;
            phase += Time.deltaTime * Mathf.Lerp(startPulseRate, endPulseRate, progress * progress);
            var pulse = 0.5f + 0.5f * Mathf.Sin(phase * Mathf.PI * 2f);
            var heat = Mathf.Clamp01(progress * 0.8f + pulse * 0.2f);
            var color = Color.Lerp(startColor, endColor, heat);
            color.a *= Mathf.Lerp(0.6f, 1f, Mathf.Max(pulse, progress));

            var center = grenade.CarriedRockCenter + ShotDepth.Offset;
            var radius = grenade.CarriedRockRadius + ringGap;
            var swell = 1f + 0.06f * pulse * (1f + progress);

            DrawRing(ring, center, radius * swell, ringWidth * Mathf.Lerp(1f, 1.8f, progress), color);
            var haloColor = color;
            haloColor.a *= haloAlpha;
            DrawRing(halo, center, (radius + haloWidth * 0.5f) * swell, haloWidth * Mathf.Lerp(1f, 1.5f, pulse), haloColor);
            DrawTicks(center, radius * swell, progress, pulse, color);
        }

        private void DrawRing(LineRenderer line, Vector3 center, float radius, float width, Color color)
        {
            line.enabled = true;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            var step = Mathf.PI * 2f / segments;
            for (var i = 0; i < segments; i++)
            {
                var angle = step * i;
                line.SetPosition(i, center + PlaneOffset(angle) * radius);
            }
        }

        // Ticks start pointing in at the rock and flare outward as the fuse runs out.
        private void DrawTicks(Vector3 center, float radius, float progress, float pulse, Color color)
        {
            var length = tickLength * Mathf.Lerp(0.4f, 1f, pulse);
            var reach = Mathf.Lerp(-length, length * (1f + progress), progress);
            var spin = phase * 0.25f;
            for (var i = 0; i < TickCount; i++)
            {
                var tick = ticks[i];
                tick.enabled = tickLength > 0f;
                if (!tick.enabled) continue;
                var dir = PlaneOffset(spin + Mathf.PI * 0.5f * i);
                tick.widthMultiplier = ringWidth * 1.2f;
                tick.startColor = color;
                tick.endColor = new Color(color.r, color.g, color.b, 0f);
                tick.SetPosition(0, center + dir * radius);
                tick.SetPosition(1, center + dir * (radius + reach));
            }
        }

        private static Vector3 PlaneOffset(float angle) =>
            GamePlane.Right * Mathf.Cos(angle) + GamePlane.Forward * Mathf.Sin(angle);
    }
}
