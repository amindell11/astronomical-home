using System;
using Combat.Targeting;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Presentation;
using Substrate;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    [RequireComponent(typeof(Image))]
    public sealed class ShieldUI : MonoBehaviour, IShipVisual, IWearsLivery
    {
        [SerializeField, Min(0.1f)] private float fullHold = 1f;

        [Tooltip("With Headstrong, how far the front arc brightens toward white, 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float headstrongHighlight = 0.4f;

        private const float RecoveryArc = 1.4f;
        private const float RecoverySpeed = 2.3f;
        private const float CompletionDuration = 0.6f;
        private static readonly int ArcLength = Shader.PropertyToID("_ArcLength");
        private static readonly int TipStrength = Shader.PropertyToID("_TipStrength");
        private static readonly int RingRotation = Shader.PropertyToID("_RingRotation");
        private static readonly int Trail = Shader.PropertyToID("_Trail");
        private static readonly int Highlight = Shader.PropertyToID("_Highlight");
        private static readonly int RingColor = Shader.PropertyToID("_Color");
        private IDamageEvents source;
        private ShipVisualRig rig;
        private Ship ship;
        private Transform root;
        private LockChannel enemyLock;
        private Image ring;
        private Material material;
        private Color? worn;
        private bool subscribed;
        private float hitAngle;
        private float hitAge = float.PositiveInfinity;
        private float breakAge = float.PositiveInfinity;
        private float fullAge = float.PositiveInfinity;
        private float recoveryAngle;
        private float recoveryAge;

        private void Awake()
        {
            ring = GetComponent<Image>();
            rig = GetComponentInParent<ShipVisualRig>();
            if (!rig) throw new InvalidOperationException("Shield ring requires a ship visual rig.");
            ship = rig.GetComponentInParent<Ship>();
            if (!ring.material || !ring.material.HasProperty(ArcLength))
                throw new InvalidOperationException("Shield ring requires its ShieldGlow material.");
            material = new Material(ring.material);
            ring.material = material;
            if (worn.HasValue) material.SetColor(RingColor, worn.Value);
            Clear();
        }

        // The ring may wear its colour before its first Awake, while its object is still inactive.
        public void Wear(in ShipLivery livery)
        {
            worn = livery.ShieldRing;
            if (material) material.SetColor(RingColor, livery.ShieldRing);
        }

        public void Bind(in ShipView view)
        {
            Unsubscribe();
            source = view.Damage ?? throw new ArgumentException("Shield ring requires damage resources.");
            root = view.Root;
            enemyLock = view.IsPlayer ? null : view.Lock;
            transform.SetPositionAndRotation(root.position - Vector3.forward * 0.05f, GamePlane.Rotation);
            var radius = 0f;
            foreach (var surface in rig.Silhouette)
            {
                var bounds = surface.localBounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var offset = transform.InverseTransformVector(surface.transform.TransformPoint(corner) - root.position);
                    radius = Mathf.Max(radius, new Vector2(offset.x, offset.y).magnitude);
                }
            }
            if (radius <= 0f) throw new InvalidOperationException("Shield ring requires a nonempty hull silhouette.");
            ring.rectTransform.sizeDelta = Vector2.one * (radius * 2f * 1.12f / 0.9f);
            Clear();
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            if (source != null) Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            Clear();
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }

        private void Subscribe()
        {
            if (subscribed) return;
            source.Shield.OnValueChanged += OnShieldChanged;
            source.Shield.OnFullyRegenerated += OnFullyRegenerated;
            source.OnDamaged += OnDamaged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            source.Shield.OnValueChanged -= OnShieldChanged;
            source.Shield.OnFullyRegenerated -= OnFullyRegenerated;
            source.OnDamaged -= OnDamaged;
            subscribed = false;
        }

        private void Clear()
        {
            hitAge = breakAge = fullAge = float.PositiveInfinity;
            recoveryAngle = -Mathf.PI * 0.5f;
            recoveryAge = 0f;
            if (ring) ring.enabled = false;
        }

        private void OnShieldChanged(float current, float previous, float max)
        {
            fullAge = float.PositiveInfinity;
            if (current >= max) hitAge = breakAge = float.PositiveInfinity;
        }

        private void OnFullyRegenerated() => fullAge = 0f;

        private void OnDamaged(AppliedDamage damage)
        {
            if (damage.Shield <= 0f) return;
            var offset = damage.Info.HitPoint - root.position;
            hitAngle = Mathf.Atan2(offset.y, offset.x);
            hitAge = 0f;
            if (source.Shield.CurrentValue <= 0f)
            {
                breakAge = 0f;
                hitAge = float.PositiveInfinity;
            }
        }

        private void LateUpdate()
        {
            if (source == null) return;
            hitAge += Time.deltaTime;
            breakAge += Time.deltaTime;
            fullAge += Time.deltaTime;
            if (!source.Shield.IsRegenerating && float.IsPositiveInfinity(fullAge)) recoveryAge = 0f;
            if (enemyLock is { IsConcealed: true })
            {
                ring.enabled = false;
                return;
            }

            if (breakAge < 0.42f)
            {
                var progress = breakAge / 0.42f;
                var fill = 1f - Smooth(progress);
                Draw(fill, hitAngle + Mathf.PI * (1f - fill),
                    Smooth(breakAge / 0.025f) * (1f - Smooth((progress - 0.65f) / 0.35f)), 1f);
            }
            else if (hitAge < 0.48f)
            {
                Draw(1.5f / (Mathf.PI * 2f), hitAngle - 0.75f,
                    Smooth(hitAge / 0.035f) * (1f - Smooth((hitAge - 0.06f) / 0.42f)), 0f);
            }
            else if (source.Shield.IsRegenerating)
            {
                recoveryAge += Time.deltaTime;
                recoveryAngle += Time.deltaTime * RecoverySpeed;
                Draw(RecoveryArc / (Mathf.PI * 2f), recoveryAngle - RecoveryArc, Smooth(recoveryAge / 0.18f), 1f, 1f);
            }
            else if (fullAge < CompletionDuration + fullHold + 0.38f)
            {
                var t = Mathf.Clamp01(fullAge / CompletionDuration);
                var progress = Smooth(t) + t * (1f - t) * (1f - t) *
                    RecoverySpeed * CompletionDuration / (Mathf.PI * 2f - RecoveryArc);
                var closedAge = fullAge - CompletionDuration;
                var highlight = Smooth(closedAge / 0.045f) * (1f - Smooth((closedAge - 0.045f) / 0.22f));
                Draw(Mathf.Lerp(RecoveryArc / (Mathf.PI * 2f), 1f, progress), recoveryAngle - RecoveryArc,
                    Smooth((recoveryAge + fullAge) / 0.18f) * (1f - Smooth((closedAge - fullHold) / 0.38f)),
                    1f - progress, 1f - progress, highlight);
            }
            else
                ring.enabled = false;
        }

        private void Draw(float fill, float start, float alpha, float tips, float trail = 0f, float highlight = 0f)
        {
            // The hangar preview's rig has no ship.
            if (ship && ship.Headstrong.Held)
            {
                ClipToFront(ref fill, ref start);
                highlight = Mathf.Max(highlight, headstrongHighlight);
            }
            transform.SetPositionAndRotation(root.position - Vector3.forward * 0.05f,
                GamePlane.Rotation * Quaternion.AngleAxis(start * Mathf.Rad2Deg - 90f, Vector3.forward));
            ring.fillAmount = fill;
            ring.color = new Color(1f, 1f, 1f, alpha);
            material.SetFloat(ArcLength, fill * Mathf.PI * 2f);
            material.SetFloat(TipStrength, tips);
            material.SetFloat(RingRotation, start - Mathf.PI * 0.5f);
            material.SetFloat(Trail, trail);
            material.SetFloat(Highlight, highlight);
            ring.enabled = alpha > 0f && fill > 0f;
        }

        // Arcs run counter-clockwise from start; an arc that leaves the front and comes back keeps its longer run.
        private void ClipToFront(ref float fill, ref float start)
        {
            const float turn = Mathf.PI * 2f;
            var span = ship.Headstrong.FrontArcHalfAngle * Mathf.Deg2Rad * 2f;
            var from = Mathf.Atan2(root.up.y, root.up.x) - span * 0.5f;
            var length = fill * turn;
            var offset = Mathf.Repeat(start - from, turn);
            var inside = Mathf.Max(0f, Mathf.Min(offset + length, span) - offset);
            var wrapped = Mathf.Clamp(offset + length - turn, 0f, span);
            if (inside + wrapped >= span - 1e-4f)
            {
                start = from;
                fill = span / turn;
                return;
            }
            start = inside >= wrapped ? from + offset : from;
            fill = Mathf.Max(inside, wrapped) / turn;
        }

        private static float Smooth(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));
    }
}
