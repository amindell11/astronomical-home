using System;
using System.Collections.Generic;
using FMODUnity;
using Ships.Keystones.Kits;
using Ships.Visuals;
using Substrate;
using Substrate.Presentation;
using UnityEngine;

namespace Ships.Keystones
{
    /// <summary>
    /// Stealth's tell: while the kit is active the hull dithers out through the hull shader's dissolve,
    /// to half for the pilot's own ship and nearly gone for an enemy. While Mirage split is up the hull
    /// first vanishes with the rest of the rig, then the hull flickers and holds a tint that the hologram copies.
    /// Over the ordinary tell the hull shimmers, and a one-shot plays as that shimmer starts, unless
    /// the sound is unset. With Ambush, the hull holds a tint after the ship shows. An enemy's minimap
    /// marker and status bars hide off the same concealment flag.
    /// </summary>
    public sealed class StealthVeil : MonoBehaviour, IPresentationPart
    {
        private static readonly int Visibility = Shader.PropertyToID("_DebrisVisibility");

        private enum TintKind { None, Mirage, Ambush }

        [SerializeField] private Stealth keystone;

        [Tooltip("How much of the hull still draws while concealed, on the player's own ship.")]
        [SerializeField, Range(0f, 1f)] private float ownVisibility = 0.5f;

        [Tooltip("How much of the hull still draws while concealed, on an enemy ship.")]
        [SerializeField, Range(0f, 1f)] private float enemyVisibility = 0.15f;

        [Tooltip("How much of the hull draws on the bright half of the tell.")]
        [SerializeField, Range(0f, 1f)] private float tellVisibility = 0.8f;

        [Tooltip("Times per second the tell swaps the hull between its concealed value and the bright value.")]
        [SerializeField] private float tellHz = 12f;

        [Tooltip("Plays once as the tell starts. Empty until authored.")]
        [SerializeField] private EventReference tellSound;

        [Tooltip("Hull colour held through the Ambush window after the ship shows.")]
        [SerializeField] private Color ambushTint = new(0.75f, 0.3f, 1f);

        [Tooltip("How far the hull shades toward the Ambush tint, 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float ambushTintStrength = 0.6f;

        [Tooltip("How much of the hull draws on the dim half of the Mirage split flicker, 0 to 1. Lower hides more of the hologram.")]
        [SerializeField, Range(0f, 1f)] private float mirageLowVisibility = 0.45f;

        [Tooltip("How much of the hull draws on the bright half of the Mirage split flicker, 0 to 1. Higher makes the hologram flash more solid.")]
        [SerializeField, Range(0f, 1f)] private float mirageHighVisibility = 0.85f;

        [Tooltip("Mirage Split flicker cycles per second. Higher flickers faster. Zero holds both ships at bright visibility.")]
        [SerializeField, Min(0f)] private float mirageFlickerHz = 10f;

        [Tooltip("Hull colour held on the real ship and its hologram while Mirage split is up.")]
        [SerializeField] private Color mirageTint = new(0.55f, 0.35f, 1f);

        [Tooltip("How far the hull shades toward the Mirage split tint, 0 to 1. 0 leaves the paint, 1 replaces it.")]
        [SerializeField, Range(0f, 1f)] private float mirageTintStrength = 0.35f;

        private Ship ship;
        private Renderer[] rigRenderers = Array.Empty<Renderer>();
        private bool hidden;
        private IReadOnlyList<Renderer> hull = Array.Empty<Renderer>();
        private MaterialPropertyBlock block;
        private bool telling;
        private float drawn = 1f;
        private HullVisuals hullVisuals;
        private TintKind tintKind;

        internal IReadOnlyList<(Renderer Renderer, Mesh Mesh)> MirageHull { get; private set; }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            ship = GetComponentInParent<Ship>();
            if (!ship || !ship.VisualRig) return;
            var rig = ship.VisualRig;
            rigRenderers = rig.GetComponentsInChildren<Renderer>(true);
            hull = rig.Silhouette;
            hullVisuals = rig.GetComponentInChildren<HullVisuals>(true);
            var meshes = new List<(Renderer, Mesh)>(hull.Count);
            foreach (var surface in hull)
            {
                var skinned = surface as SkinnedMeshRenderer;
                if (skinned)
                    meshes.Add((surface, skinned.sharedMesh));
                else if (surface && surface.TryGetComponent<MeshFilter>(out var filter))
                    meshes.Add((surface, filter.sharedMesh));
            }
            MirageHull = meshes;
        }

        public void ApplyPresentation(bool visible) => enabled = visible;

        private void OnDisable()
        {
            telling = false;
            HideRig(false);
            Draw(1f);
            if (tintKind != TintKind.None && hullVisuals) hullVisuals.ReleaseFlash(this);
            tintKind = TintKind.None;
        }

        private void LateUpdate()
        {
            if (!ship) return;
            var vanishing = keystone.Vanishing;
            HideRig(vanishing);
            var now = !vanishing && keystone.Telling;
            if (now && !telling) PlayTell();
            telling = now;
            Draw(HullVisibility(now));
            ApplyTint();
        }

        private void HideRig(bool hide)
        {
            if (hidden == hide) return;
            hidden = hide;
            // The rig must still receive death events from collisions during a dodge.
            foreach (var surface in rigRenderers)
                if (surface) surface.forceRenderingOff = hide;
        }

        private float HullVisibility(bool tellingNow)
        {
            if (!keystone.Active) return 1f;
            if (keystone.Miraging)
                return Mathf.Repeat(Time.time * mirageFlickerHz, 1f) < 0.5f ? mirageHighVisibility : mirageLowVisibility;
            var concealed = ship.CompareTag(TagNames.Player) ? ownVisibility : enemyVisibility;
            if (!tellingNow) return concealed;
            var bright = Mathf.Repeat(Time.time * tellHz, 1f) < 0.5f;
            return bright ? tellVisibility : concealed;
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

        private void ApplyTint()
        {
            if (!hullVisuals) return;
            var kind = keystone.Miraging ? TintKind.Mirage
                : keystone.AmbushLingering ? TintKind.Ambush
                : TintKind.None;
            if (kind == tintKind) return;
            if (tintKind != TintKind.None) hullVisuals.ReleaseFlash(this);
            tintKind = kind;
            if (kind == TintKind.Mirage) hullVisuals.HoldFlash(this, mirageTint, mirageTintStrength);
            else if (kind == TintKind.Ambush) hullVisuals.HoldFlash(this, ambushTint, ambushTintStrength);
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
