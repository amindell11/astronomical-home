using System;
using Ships.Keystones.Kits;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ships.Keystones.Tells
{
    public sealed class ShockCounterTell : MonoBehaviour, IPresentationPart
    {
        private const int Segments = 64;

        [Tooltip("The Guard Dash whose first blocked hit each activation starts the shockwave.")]
        [SerializeField] private GuardDash guard;

        [Tooltip("Unlit transparent line material that accepts vertex colour and alpha for the shockwave.")]
        [SerializeField] private Material ringMaterial;

        [Tooltip("Seconds the wave takes to reach its full radius and disappear. Shorter values make the discharge snappier.")]
        [SerializeField, Min(0.01f)] private float duration = 0.28f;

        [Tooltip("Width of the bright ring in world units. Higher values make the leading edge bolder.")]
        [SerializeField, Min(0.01f)] private float width = 0.25f;

        private LineRenderer core;
        private LineRenderer glow;
        private Vector3 centre;
        private float reach;
        private float elapsed;
        private bool playing;

        private void Awake()
        {
            if (!guard || !ringMaterial)
                throw new InvalidOperationException($"{name} needs a Guard Dash and shockwave material.");
            glow = MakeRing("Shock counter glow");
            core = MakeRing("Shock counter core");
        }

        private LineRenderer MakeRing(string label)
        {
            var root = new GameObject(label);
            root.transform.SetParent(transform, false);
            var ring = root.AddComponent<LineRenderer>();
            ring.sharedMaterial = ringMaterial;
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = Segments;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            return ring;
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            if (!playing && core && glow) core.enabled = glow.enabled = false;
        }

        private void OnEnable() => guard.ShockCountered += Discharge;

        private void OnDisable()
        {
            guard.ShockCountered -= Discharge;
            playing = false;
            core.enabled = glow.enabled = false;
        }

        private void Discharge(Vector3 at, float radius)
        {
            centre = at - GamePlane.Normal * 0.15f;
            reach = radius;
            elapsed = 0f;
            playing = true;
            Draw(0f);
            core.enabled = glow.enabled = true;
        }

        private void LateUpdate()
        {
            if (!playing) return;
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                playing = false;
                core.enabled = glow.enabled = false;
                return;
            }
            Draw(elapsed / duration);
        }

        private void Draw(float t)
        {
            var radius = reach * (1f - (1f - t) * (1f - t));
            for (var i = 0; i < Segments; i++)
            {
                var angle = i * (2f * Mathf.PI / Segments);
                var at = centre + GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                core.SetPosition(i, at);
                glow.SetPosition(i, at);
            }

            var alpha = 1f - t * t;
            core.widthMultiplier = width * Mathf.Lerp(1.6f, 0.35f, t);
            glow.widthMultiplier = core.widthMultiplier * 3f;
            core.startColor = core.endColor = new Color(1f, 0.97f, 0.8f, alpha);
            glow.startColor = glow.endColor = new Color(1f, 0.64f, 0.12f, alpha * 0.42f);
        }
    }
}
