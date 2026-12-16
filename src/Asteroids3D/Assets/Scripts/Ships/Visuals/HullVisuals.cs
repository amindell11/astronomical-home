using System.Collections.Generic;
using Combat.Targeting;
using Damage;
using Ships.Damage;
using Ships.Presentation;
using Ships.Status;
using UnityEngine;
using Utils;

namespace Ships.Visuals
{
    /// <summary>
    /// Owns hull hit flashes, held keystone colors, status tints, limpet blinking, and pooled
    /// wingtip scrape sparks across the authored hull surfaces, re-reading its colors on every wear.
    /// A held color takes priority over a status tint, and a status tint over damage, including on
    /// hulls whose other damage effects are disabled. Each holder owns its own request; the most
    /// recently started one still held shows. Subscribes to the collision channel to spawn scrape
    /// sparks at outer-wing asteroid grazes.
    /// </summary>
    public sealed class HullVisuals : MonoBehaviour, IShipVisual, IWearsLivery
    {
        [SerializeField] private Color flashColor = new(1f, 0.65f, 0.32f);
        [SerializeField, Min(0.07f)] private float flashTime = 0.36f;
        [Tooltip("How far a status effect's tint pulls the hull toward its colour, 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float statusTintStrength = 0.6f;

        [Header("Limpet")]
        [SerializeField] private Color limpetBlink = Color.red;
        [Tooltip("Hull blinks per second when a limpet charge sticks.")]
        [SerializeField, Min(0.1f)] private float blinkRateAtStick = 3f;
        [Tooltip("Hull blinks per second as its fuse runs out.")]
        [SerializeField, Min(0.1f)] private float blinkRateAtFuse = 12f;

        [Header("Scrape")]
        [Tooltip("Pooled spark VFX spawned at the wingtip contact point when an outer hull scrapes an asteroid without hitting the inner bumper. Leave empty to suppress scrape sparks.")]
        [SerializeField] private PooledVFX scrapeSparksPrefab;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int DamageFlash = Shader.PropertyToID("_DamageFlash");
        private static readonly int ContourColor = Shader.PropertyToID("_ContourColor");
        private readonly List<Renderer> surfaces = new();
        private readonly List<Color> surfaceColors = new();
        private readonly List<Renderer> contours = new();
        private readonly List<Color> contourColors = new();
        private readonly List<(object owner, Color color, float strength)> holds = new();
        private readonly List<ICarriedCharge> riders = new();
        private readonly object limpetOwner = new();
        private MaterialPropertyBlock block;
        private ShipVisualRig rig;
        private Renderer[] renderers;
        private IDamageEvents source;
        private StatusEffects status;
        private LockChannel carried;
        private CollisionChannel collisions;
        private float blinkPhase;
        private bool blinkLit;
        private Color? shownTint;
        private bool subscribed;
        private bool flashHeld;
        private float elapsed = float.PositiveInfinity;

        private void Awake()
        {
            rig = GetComponentInParent<ShipVisualRig>(true);
            renderers = rig.GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            Scan();
        }

        private void Scan()
        {
            surfaces.Clear();
            surfaceColors.Clear();
            contours.Clear();
            contourColors.Clear();
            surfaces.AddRange(rig.Silhouette);
            foreach (var surface in surfaces)
                surfaceColors.Add(Worn(surface, BaseColor));
            // The hangar preview strips rig parts between Awake and its wear.
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty(ContourColor)) continue;
                contours.Add(renderer);
                contourColors.Add(Worn(renderer, ContourColor));
            }
        }

        // A restyled slot carries the ship's own color in its slot block.
        private Color Worn(Renderer renderer, int color)
        {
            renderer.GetPropertyBlock(block, 0);
            if (!block.HasColor(color)) renderer.GetPropertyBlock(block);
            return block.HasColor(color) ? block.GetColor(color) : renderer.sharedMaterial.GetColor(color);
        }

        public void Wear(in ShipLivery livery) => Scan();

        public void Bind(in ShipView view)
        {
            Unsubscribe();
            source = view.Damage;
            status = view.Status;
            carried = view.Lock;
            collisions = view.Collisions;
            if (!isActiveAndEnabled) return;
            if (scrapeSparksPrefab) SimplePool<PooledVFX>.Warm(scrapeSparksPrefab, 4);
            Subscribe();
        }

        private void OnEnable()
        {
            Subscribe();
            if (holds.Count > 0) ShowHeld();
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopBlink();
            shownTint = null;
            elapsed = float.PositiveInfinity;
            ApplyDamageFlash(0f);
        }

        private void Subscribe()
        {
            if (subscribed || (source == null && carried == null && collisions == null)) return;
            if (source != null)
            {
                source.OnDamaged += TriggerFlash;
                source.Health.OnValueChanged += OnHealthChanged;
            }
            if (carried != null) carried.Carried += Carry;
            if (collisions != null) collisions.Occurred += OnCollision;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (source != null)
            {
                source.OnDamaged -= TriggerFlash;
                source.Health.OnValueChanged -= OnHealthChanged;
            }
            if (carried != null) carried.Carried -= Carry;
            if (collisions != null) collisions.Occurred -= OnCollision;
            subscribed = false;
        }

        private void OnCollision(ShipCollision collision)
        {
            if (collision.IsScrape && scrapeSparksPrefab)
                SimplePool<PooledVFX>.Get(scrapeSparksPrefab, collision.Point, Quaternion.identity);
        }

        private void Carry(ICarriedCharge charge)
        {
            void End()
            {
                charge.Ended -= End;
                riders.Remove(charge);
            }

            charge.Ended += End;
            riders.Add(charge);
        }

        private void LateUpdate()
        {
            if (riders.Count == 0)
            {
                StopBlink();
                return;
            }

            var fuse = 0f;
            foreach (var rider in riders)
                fuse = Mathf.Max(fuse, rider.FuseProgress);
            blinkPhase += Mathf.Lerp(blinkRateAtStick, blinkRateAtFuse, fuse) * Time.deltaTime;
            var lit = Mathf.Repeat(blinkPhase, 1f) < 0.5f;
            if (lit == blinkLit) return;
            blinkLit = lit;
            if (lit) HoldFlash(limpetOwner, limpetBlink);
            else ReleaseFlash(limpetOwner);
        }

        private void StopBlink()
        {
            blinkPhase = 0f;
            if (!blinkLit) return;
            blinkLit = false;
            ReleaseFlash(limpetOwner);
        }

        private void OnHealthChanged(float current, float previous, float max)
        {
            if (current < max || flashHeld || shownTint.HasValue) return;
            elapsed = float.PositiveInfinity;
            ApplyDamageFlash(0f);
        }

        private void TriggerFlash(AppliedDamage damage)
        {
            if (damage.Hull <= 0f || flashHeld) return;
            elapsed = 0f;
        }

        private void Update()
        {
            if (flashHeld) return;
            if (status != null) Tint(StatusTint.Of(status));
            if (shownTint.HasValue || elapsed >= flashTime) return;
            elapsed += Time.deltaTime;
            var attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.035f));
            var decay = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.06f) / (flashTime - 0.06f)));
            ApplyDamageFlash(attack * decay);
        }

        public void HoldFlash(object owner, Color color, float strength = 1f)
        {
            var index = holds.FindIndex(hold => hold.owner == owner);
            if (index < 0) holds.Add((owner, color, strength));
            else holds[index] = (owner, color, strength);
            ShowHeld();
        }

        public void ReleaseFlash(object owner)
        {
            holds.RemoveAll(hold => hold.owner == owner);
            ShowHeld();
        }

        private void ShowHeld()
        {
            flashHeld = holds.Count > 0;
            shownTint = null;
            elapsed = float.PositiveInfinity;
            ApplyDamageFlash(0f);
            if (!flashHeld) return;
            var (_, color, strength) = holds[holds.Count - 1];
            Paint(color, strength);
        }

        private void Tint(Color? tint)
        {
            if (tint == shownTint) return;
            shownTint = tint;
            elapsed = float.PositiveInfinity;
            ApplyDamageFlash(0f);
            if (tint is { } color) Paint(color, statusTintStrength);
        }

        private void Paint(Color color, float strength)
        {
            for (var i = 0; i < surfaces.Count; i++)
                SetSurface(i, Color.Lerp(surfaceColors[i], color, strength), strength);
        }

        private void ApplyDamageFlash(float strength)
        {
            for (var i = 0; i < surfaces.Count; i++)
                SetSurface(i, Color.Lerp(surfaceColors[i], flashColor, strength * 0.25f), strength * 0.25f);
            for (var i = 0; i < contours.Count; i++)
            {
                var contour = contours[i];
                if (!contour) continue;
                contour.GetPropertyBlock(block);
                block.SetColor(ContourColor, Color.Lerp(contourColors[i], flashColor, strength));
                contour.SetPropertyBlock(block);
            }
        }

        private void SetSurface(int index, Color color, float strength)
        {
            var surface = surfaces[index];
            if (!surface) return;
            surface.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            if (surface.sharedMaterial.HasProperty(DamageFlash)) block.SetFloat(DamageFlash, strength);
            surface.SetPropertyBlock(block);
        }
    }
}
