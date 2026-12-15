using System.Collections.Generic;
using Combat.Weapons.Arsenal;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Combat.Weapons.Tells
{
    [RequireComponent(typeof(Rippers))]
    public sealed class ArcWebTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("Template for the bright cyan-white core of each lightning bolt; cloned once per possible node pair.")]
        [SerializeField] private LineRenderer coreTemplate;
        [Tooltip("Template for the wider electric-blue glow under each bolt; cloned once per possible node pair.")]
        [SerializeField] private LineRenderer glowTemplate;
        [Tooltip("Jagged segments per bolt. More reads as finer crackle; around 8 to 10 stays legible at game zoom.")]
        [SerializeField, Range(2, 16)] private int segments = 9;
        [Tooltip("Sideways jitter of each bolt kink in metres. Larger makes wilder lightning but blurs where the fence actually runs.")]
        [SerializeField, Min(0f)] private float jitter = 0.45f;
        [Tooltip("Times per second the bolt shape re-rolls. Higher crackles faster.")]
        [SerializeField, Min(1f)] private float crackleRate = 30f;

        private static readonly Color Core = new(0.85f, 1f, 1f);
        private static readonly Color Glow = new(0.25f, 0.55f, 1f, 0.55f);

        private Rippers gun;
        private readonly List<LineRenderer> cores = new();
        private readonly List<LineRenderer> glows = new();

        private void Awake()
        {
            gun = GetComponent<Rippers>();
            Fill(coreTemplate, cores);
            Fill(glowTemplate, glows);
        }

        private void Fill(LineRenderer template, List<LineRenderer> into)
        {
            template.positionCount = segments + 1;
            template.useWorldSpace = true;
            into.Add(template);
            for (var i = 1; i < gun.ArcMaxLinks; i++)
                into.Add(Instantiate(template, template.transform.parent));
        }

        private void OnDisable() => Hide(0);

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            if (!visible) Hide(0);
        }

        private void Hide(int from)
        {
            for (var i = from; i < cores.Count; i++)
                if (cores[i]) cores[i].enabled = false;
            for (var i = from; i < glows.Count; i++)
                if (glows[i]) glows[i].enabled = false;
            if (cores.Count == 0 && coreTemplate) coreTemplate.enabled = false;
            if (glows.Count == 0 && glowTemplate) glowTemplate.enabled = false;
        }

        private void Update()
        {
            var links = Mathf.Min(gun.ArcLinkCount, cores.Count);
            var roll = Mathf.Floor(Time.time * crackleRate);
            for (var i = 0; i < links; i++)
            {
                gun.ArcLink(i, out var from, out var to);
                var flicker = Mathf.PerlinNoise(roll * 0.31f, i * 1.9f);
                Bolt(glows[i], from, to, roll, i, 0.32f + 0.12f * flicker, Glow);
                Bolt(cores[i], from, to, roll, i, 0.09f + 0.05f * flicker, Color.Lerp(Core, Color.white, flicker));
            }
            Hide(links);
        }

        private void Bolt(LineRenderer line, Vector3 from, Vector3 to, float roll, int link, float width, Color color)
        {
            line.enabled = true;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            var lift = GamePlane.Normal * 0.15f;
            var side = Vector3.Cross(to - from, GamePlane.Normal).normalized;
            for (var k = 0; k <= segments; k++)
            {
                var t = k / (float)segments;
                var kink = k == 0 || k == segments ? 0f : (Mathf.PerlinNoise(roll * 0.73f + k * 1.37f, link * 2.3f) - 0.5f) * 2f * jitter;
                line.SetPosition(k, Vector3.Lerp(from, to, t) + side * kink - lift);
            }
        }
    }
}
