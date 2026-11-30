using System;
using System.Collections.Generic;
using FMODUnity;
using Ships.Keystones.Kits;
using Substrate.Presentation;
using UnityEngine;

namespace Ships.Keystones.Tells
{
    /// <summary>
    /// Overdrive's Orbit tell: while the hull passes through rocks it draws translucent through the hull
    /// shader's dissolve. Over the window's last stretch it flickers toward a brighter value, and a
    /// one-shot plays as the flicker starts, unless the sound is unset; it goes solid once the hull
    /// stops passing rocks.
    /// </summary>
    public sealed class OrbitGhostVeil : MonoBehaviour, IPresentationPart
    {
        private static readonly int Visibility = Shader.PropertyToID("_DebrisVisibility");

        [Tooltip("The Overdrive kit whose rock-passing state turns the hull translucent and whose window end flickers it.")]
        [SerializeField] private Overdrive keystone;

        [Tooltip("How much of the hull still draws while it passes through rocks.")]
        [SerializeField, Range(0f, 1f)] private float ghostVisibility = 0.5f;

        [Tooltip("How much of the hull draws on the bright half of the flicker.")]
        [SerializeField, Range(0f, 1f)] private float tellVisibility = 0.85f;

        [Tooltip("Times per second the flicker swaps the hull between its ghost value and the bright value.")]
        [SerializeField] private float tellHz = 12f;

        [Tooltip("Plays once as the flicker starts. Empty until authored.")]
        [SerializeField] private EventReference tellSound;

        private Ship ship;
        private IReadOnlyList<Renderer> hull = Array.Empty<Renderer>();
        private MaterialPropertyBlock block;
        private bool telling;
        private float drawn = 1f;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            ship = GetComponentInParent<Ship>();
            if (!ship || !ship.VisualRig) return;
            hull = ship.VisualRig.Silhouette;
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void OnDisable()
        {
            telling = false;
            Draw(1f);
        }

        private void LateUpdate()
        {
            if (!ship) return;
            var now = keystone.GhostTelling;
            if (now && !telling) PlayTell();
            telling = now;
            Draw(HullVisibility(now));
        }

        private float HullVisibility(bool tellingNow)
        {
            if (!keystone.PassesRocks) return 1f;
            if (!tellingNow) return ghostVisibility;
            var bright = Mathf.Repeat(Time.time * tellHz, 1f) < 0.5f;
            return bright ? tellVisibility : ghostVisibility;
        }

        private void Draw(float visibility)
        {
            if (visibility == drawn || !ship) return;
            drawn = visibility;
            foreach (var renderer in hull)
            {
                if (!renderer) continue;
                renderer.GetPropertyBlock(block);
                block.SetFloat(Visibility, visibility);
                renderer.SetPropertyBlock(block);
            }
        }

        private void PlayTell()
        {
            if (tellSound.IsNull) return;
            var instance = RuntimeManager.CreateInstance(tellSound);
            instance.set3DAttributes(RuntimeUtils.To3DAttributes(ship.transform, ship.Rigidbody));
            instance.start();
            instance.release();
        }
    }
}
