using System;
using Combat.Projectiles.Visual;
using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons.Tells
{
    /// <summary>Arrival Nova's tell: a gold shock ring bursts out from where the blink landed as the starburst leaves.</summary>
    [RequireComponent(typeof(Scatterguns))]
    public sealed class ArrivalNovaTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Unlit transparent line material the shock ring draws with. Required.")]
        [SerializeField] private Material lineMaterial;

        [Tooltip("Seconds the shock ring takes to expand and fade. Range 0.1-0.6; higher values linger longer on the arrival point.")]
        [SerializeField, Min(0.05f)] private float duration = 0.26f;

        [Tooltip("Ring radius in world units as it leaves the arrival point. Range 0-2; higher values start the burst already wide around the hull.")]
        [SerializeField, Min(0f)] private float startRadius = 0.6f;

        [Tooltip("Ring radius in world units when it has fully expanded. Range 2-12; higher values throw the shock ring wider, best kept near the pellets' reach.")]
        [SerializeField, Min(0.1f)] private float endRadius = 6.5f;

        [Tooltip("Ring line width in world units at the start of the burst; it thins to nothing as the ring fades. Range 0.05-1; higher values draw a heavier shock front.")]
        [SerializeField, Min(0.01f)] private float startWidth = 0.42f;

        [Tooltip("Ring colour at the start of the burst; the alpha fades to zero over the duration.")]
        [SerializeField] private Color color = new Color(1f, 0.78f, 0.28f, 1f);

        [Tooltip("Straight edges used to draw the ring. Range 16-96; higher values make a rounder ring.")]
        [SerializeField, Min(8)] private int segments = 40;

        private Scatterguns scattergun;
        private LineRenderer ring;
        private Vector3 center;
        private float age = float.PositiveInfinity;

        internal bool RingVisible => ring && ring.enabled;

        private void Awake()
        {
            if (!lineMaterial) throw new InvalidOperationException($"{nameof(ArrivalNovaTell)} on '{name}' needs its line material.");
            scattergun = GetComponent<Scatterguns>();
            var child = new GameObject("ArrivalNovaRing");
            child.transform.SetParent(transform, false);
            ring = child.AddComponent<LineRenderer>();
            ring.sharedMaterial = lineMaterial;
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = segments;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
        }

        private void OnEnable() => scattergun.ArrivalNovaFired += Burst;

        private void OnDisable()
        {
            scattergun.ArrivalNovaFired -= Burst;
            age = float.PositiveInfinity;
            if (ring) ring.enabled = false;
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            // Presentation can be applied before Awake.
            if (!visible && ring) ring.enabled = false;
        }

        private void Burst(Vector3 position)
        {
            center = GamePlane.WorldPointOnPlane(position) + ShotDepth.Offset;
            age = 0f;
            Draw(0f);
        }

        private void LateUpdate()
        {
            if (float.IsPositiveInfinity(age)) return;
            age += Time.deltaTime;
            var t = age / duration;
            if (t >= 1f)
            {
                age = float.PositiveInfinity;
                ring.enabled = false;
                return;
            }
            Draw(t);
        }

        private void Draw(float t)
        {
            var eased = 1f - (1f - t) * (1f - t);
            var radius = Mathf.Lerp(startRadius, endRadius, eased);
            var faded = color;
            faded.a *= 1f - t;
            ring.enabled = true;
            ring.widthMultiplier = Mathf.Lerp(startWidth, 0f, t);
            ring.startColor = ring.endColor = faded;
            var step = Mathf.PI * 2f / segments;
            for (var i = 0; i < segments; i++)
            {
                var angle = step * i;
                var offset = GamePlane.Right * Mathf.Cos(angle) + GamePlane.Forward * Mathf.Sin(angle);
                ring.SetPosition(i, center + offset * radius);
            }
        }
    }
}
