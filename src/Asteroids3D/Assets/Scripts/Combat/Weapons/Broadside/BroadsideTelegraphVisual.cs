using System;
using System.Collections.Generic;
using Substrate;
using Substrate.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Combat.Weapons.Broadside
{
    /// <summary>
    /// Lane tell for <see cref="BroadsideBattery"/>. While the battery is telegraphing, one line
    /// per active-flank muzzle runs from that muzzle along the locked direction for the lane length,
    /// narrowing and brightening as the wind-up completes. Headless play hides the lines
    /// through <see cref="ApplyPresentation"/>.
    /// </summary>
    [RequireComponent(typeof(BroadsideBattery))]
    public sealed class BroadsideTelegraphVisual : MonoBehaviour, IPresentationPart
    {
        private const float WideWidth = 0.42f;
        private const float NarrowWidth = 0.07f;
        private const float DimAlpha = 0.28f;

        private static readonly Color LaneRgb = new(1f, 0.62f, 0.18f, 1f);

        [Tooltip("Material for the telegraph lanes. Empty uses Sprites/Default resolved once in Awake.")]
        [SerializeField] private Material lineMaterial;

        private readonly List<LineRenderer> lines = new();
        private BroadsideBattery battery;
        private Material fallback;
        private Material activeMaterial;

        private void Awake()
        {
            battery = GetComponent<BroadsideBattery>();
            activeMaterial = ResolveMaterial();
            EnsureLines(Mathf.Max(battery.PortMuzzleCount, battery.StarboardMuzzleCount));
            HideLines();
        }

        private void OnDestroy()
        {
            if (fallback) Destroy(fallback);
        }

        public void ApplyPresentation(bool visible)
        {
            enabled = visible;
            HideLines();
        }

        private void OnDisable() => HideLines();

        private void LateUpdate()
        {
            if (!battery.IsTelegraphing)
            {
                HideLines();
                return;
            }

            var muzzles = battery.ActiveMuzzles;
            EnsureLines(muzzles.Count);
            var progress = battery.TelegraphProgress;
            var width = Mathf.Lerp(WideWidth, NarrowWidth, progress);
            var color = LaneRgb;
            color.a = Mathf.Lerp(DimAlpha, 1f, progress);
            var dir = battery.LockedWorldDirection;
            var length = battery.TelegraphLength;

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (i >= muzzles.Count)
                {
                    line.enabled = false;
                    continue;
                }

                var origin = GamePlane.WorldPointOnPlane(muzzles[i].position);
                line.startWidth = line.endWidth = width;
                line.startColor = line.endColor = color;
                line.SetPosition(0, origin);
                line.SetPosition(1, origin + dir * length);
                line.enabled = true;
            }
        }

        private void EnsureLines(int count)
        {
            while (lines.Count < count)
                lines.Add(CreateLine(lines.Count));
        }

        private LineRenderer CreateLine(int index)
        {
            var child = new GameObject($"BroadsideLane{index}");
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.loop = false;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.sharedMaterial = activeMaterial;
            line.enabled = false;
            return line;
        }

        private void HideLines()
        {
            for (var i = 0; i < lines.Count; i++)
                lines[i].enabled = false;
        }

        private Material ResolveMaterial()
        {
            if (lineMaterial) return lineMaterial;
            var shader = Shader.Find("Sprites/Default");
            if (!shader)
                throw new InvalidOperationException(
                    $"{nameof(BroadsideTelegraphVisual)} on '{name}' has no line material and Sprites/Default is missing.");
            fallback = new Material(shader) { name = "BroadsideTelegraph" };
            return fallback;
        }
    }
}
