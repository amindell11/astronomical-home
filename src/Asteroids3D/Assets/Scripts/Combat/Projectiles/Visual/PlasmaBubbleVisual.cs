using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Projectiles.Visual
{
    [RequireComponent(typeof(PlasmaBubble))]
    public sealed class PlasmaBubbleVisual : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Outer membrane ring drawn at the bubble's hit radius, so the hitbox reads exactly.")]
        [SerializeField] private LineRenderer membrane;
        [Tooltip("Inner pulsing core ring, counter-rotating inside the membrane.")]
        [SerializeField] private LineRenderer core;
        [Tooltip("Seconds the bubble takes to swell from a point to full size after launch. Shorter pops in harder.")]
        [SerializeField, Min(0.01f)] private float popInSeconds = 0.12f;
        [Tooltip("Seconds before expiry the bubble starts to shrink and fade, warning that the lane is about to clear.")]
        [SerializeField, Min(0.01f)] private float fadeOutSeconds = 0.35f;
        [Tooltip("Breathing amplitude as a fraction of the radius. Larger reads as a wobblier, more organic bubble; keep small so the hitbox edge stays honest.")]
        [SerializeField, Range(0f, 0.3f)] private float breathe = 0.06f;

        private static readonly Color Cyan = new(0.35f, 0.95f, 1f);
        private static readonly Color Magenta = new(1f, 0.3f, 0.95f);
        private const int Points = 40;

        private PlasmaBubble bubble;

        private void Awake()
        {
            bubble = GetComponent<PlasmaBubble>();
            Shape(membrane);
            Shape(core);
        }

        private static void Shape(LineRenderer ring)
        {
            ring.positionCount = Points;
            ring.loop = true;
            ring.useWorldSpace = true;
        }

        private void OnDisable() => Show(false);

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            Show(visible);
        }

        private void Show(bool visible)
        {
            if (membrane) membrane.enabled = visible;
            if (core) core.enabled = visible;
        }

        private void Update()
        {
            var age = bubble.Age;
            var pop = Mathf.SmoothStep(0f, 1f, age / popInSeconds);
            var fade = Mathf.Clamp01((bubble.Lifetime - age) / fadeOutSeconds);
            var size = pop * Mathf.Lerp(0.55f, 1f, fade) * (1f + breathe * Mathf.Sin(Time.time * 7f));
            var radius = bubble.Radius * size;
            var centre = transform.position - GamePlane.Normal * 0.08f;
            Show(true);

            membrane.widthMultiplier = 0.13f * Mathf.Lerp(0.4f, 1f, fade);
            membrane.startColor = Color.Lerp(Cyan, Magenta, 0.5f + 0.5f * Mathf.Sin(Time.time * 3f)) * new Color(1f, 1f, 1f, fade);
            membrane.endColor = membrane.startColor;
            Draw(membrane, centre, radius, Time.time * 0.6f, 0.04f);

            var throb = 0.5f + 0.5f * Mathf.Sin(Time.time * 13f);
            core.widthMultiplier = 0.08f * Mathf.Lerp(0.7f, 1.3f, throb) * fade;
            core.startColor = core.endColor = Color.Lerp(Magenta, Color.white, 0.4f + 0.4f * throb) * new Color(1f, 1f, 1f, fade);
            Draw(core, centre, radius * Mathf.Lerp(0.38f, 0.5f, throb), -Time.time * 2.1f, 0.12f);
        }

        private static void Draw(LineRenderer ring, Vector3 centre, float radius, float phase, float wobble)
        {
            for (var i = 0; i < Points; i++)
            {
                var angle = 2f * Mathf.PI * i / Points + phase;
                var r = radius * (1f + wobble * Mathf.Sin(angle * 3f + phase * 4f));
                ring.SetPosition(i, centre + GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r));
            }
        }
    }
}
