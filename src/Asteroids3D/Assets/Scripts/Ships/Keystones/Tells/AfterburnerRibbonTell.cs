using System;
using System.Collections.Generic;
using Ships.Keystones.Kits;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ships.Keystones.Tells
{
    public sealed class AfterburnerRibbonTell : MonoBehaviour, IPresentationPart
    {
        [Tooltip("The Overdrive kit that records the world-space wake and reports each point's age.")]
        [SerializeField] private Overdrive keystone;

        [Tooltip("Unlit transparent line material that accepts vertex colour and alpha for the hot wake.")]
        [SerializeField] private Material ribbonMaterial;

        private readonly List<LineRenderer> strokes = new();
        private readonly Gradient gradient = new();

        private void Awake()
        {
            if (!keystone || !ribbonMaterial)
                throw new InvalidOperationException($"{name} needs Overdrive and a ribbon material.");
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void OnDisable() => HideFrom(0);

        private void LateUpdate()
        {
            var nodes = keystone.RibbonNodes;
            var drawn = 0;
            var start = 0;
            while (start < nodes.Count)
            {
                var end = start + 1;
                while (end < nodes.Count && nodes[end].Stroke == nodes[start].Stroke) end++;
                Draw(Stroke(drawn++), nodes, start, end);
                start = end;
            }
            HideFrom(drawn);
        }

        private LineRenderer Stroke(int index)
        {
            if (index < strokes.Count) return strokes[index];
            var root = new GameObject("Afterburner ribbon");
            root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = ribbonMaterial;
            line.useWorldSpace = true;
            line.numCapVertices = 8;
            line.numCornerVertices = 4;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            strokes.Add(line);
            return line;
        }

        private void HideFrom(int index)
        {
            for (var i = index; i < strokes.Count; i++) strokes[i].enabled = false;
        }

        private void Draw(LineRenderer line, IReadOnlyList<AfterburnerRibbonWake.Node> nodes, int start, int end)
        {
            var count = end - start;
            line.positionCount = Mathf.Max(2, count);
            for (var i = 0; i < count; i++)
                line.SetPosition(i, GamePlane.PlanePointToWorld(nodes[start + i].Position) - GamePlane.Normal * 0.12f);
            if (count == 1) line.SetPosition(1, line.GetPosition(0) + GamePlane.Right * 0.01f);

            var keys = Mathf.Clamp(count, 2, 8);
            var colours = new GradientColorKey[keys];
            var alphas = new GradientAlphaKey[keys];
            var widths = new Keyframe[keys];
            for (var i = 0; i < keys; i++)
            {
                var t = i / (float)(keys - 1);
                var node = nodes[start + Mathf.RoundToInt(t * (count - 1))];
                var age = Mathf.Clamp01(keystone.RibbonAge(node) / keystone.RibbonLifetime);
                var ink = age < 0.35f
                    ? Color.Lerp(new Color(1f, 0.98f, 0.8f), new Color(1f, 0.46f, 0.06f), age / 0.35f)
                    : Color.Lerp(new Color(1f, 0.46f, 0.06f), new Color(0.8f, 0.12f, 0.01f), (age - 0.35f) / 0.65f);
                colours[i] = new GradientColorKey(ink, t);
                alphas[i] = new GradientAlphaKey(Mathf.Sqrt(1f - age) * 0.9f, t);
                widths[i] = new Keyframe(t, Mathf.Lerp(0.25f, 1f, 1f - age));
            }
            gradient.SetKeys(colours, alphas);
            line.colorGradient = gradient;
            line.widthCurve = new AnimationCurve(widths);
            line.widthMultiplier = keystone.RibbonHalfWidth * 2f;
            line.enabled = true;
        }
    }
}
