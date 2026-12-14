using Balance;
using System;
using System.Collections.Generic;
using Damage;
using Ships.Damage;
using UnityEngine;
using Utils;
using Substrate;
using Ships.Keystones.Kits;
using Ships.Status;
using Ships.Presentation;

namespace Combat.Projectiles
{
    /// <summary>Expanding concussion wavefront: each damageable is hit exactly once as the frontier first overlaps it, damage/impulse scaled by <see cref="Falloff"/>; hits everything but other shooters' live ordnance — its own shooter included — so the dropper must outrun their own blast.</summary>
    public class ConcussionWave : MonoBehaviour, IBlastFront
    {
        [Header("Wave")]
        [Stat, SerializeField, Min(0.01f)] private float maxRadius = 12f;
        [Stat, SerializeField, Min(0.01f)] private float expandSpeed = 20f;

        [Header("Effect")]
        [Stat, SerializeField, Min(0f)] private float maxDamage = 50f;
        [Tooltip("Falloff curve exponent: 1 = linear; below 1 holds damage up toward the rim.")]
        [Stat, SerializeField, Min(0.01f)] private float damageFalloffPower = 1f;
        [Tooltip("Impulse at the center, applied where the wavefront meets each hull; spin comes from that offset.")]
        [Stat, SerializeField, Min(0f)] private float impulse = 8000f;
        [Tooltip("Falloff curve exponent: 1 = linear; above 1 concentrates the push at the center.")]
        [Stat, SerializeField, Min(0.01f)] private float impulseFalloffPower = 1f;
        [SerializeField, Min(0f)] private float waveMass = 1f;
        [SerializeField] private LayerMask sweepMask = -1;

        private readonly HashSet<Collider> resolved = new();
        private readonly HashSet<IDamageable> swept = new();
        private float radius;
        private int hullLayers;
        private Ships.Registry.ShipId attackerId;
        private Ships.Ship attacker;
        private IShooter source;
        private float damageScale = 1f;
        private float radiusScale = 1f;
        private float pushScale = 1f;
        private float enginesOutSeconds;
        private Word? shotWord;

        public float Radius => radius;

        // This detonation's reach and centre damage under the shooter's weapon mods; a prefab asset reads them unscaled.
        public float MaxRadius => maxRadius * radiusScale;
        public float MaxDamage => maxDamage * damageScale;
        internal float ExpandSpeed => expandSpeed;
        internal float Impulse => impulse;
        internal float ImpulseFalloffPower => impulseFalloffPower;
        public bool Pulls => pushScale < 0f;

        private void Awake()
        {
            hullLayers = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);
            if (sweepMask == -1)
                sweepMask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid, LayerIds.Projectile, LayerIds.Missile);
        }

        /// <summary>Raised by <see cref="Begin"/> — a live detonation, unlike OnEnable, which pool warmup also triggers.</summary>
        public event Action Begun;

        /// <summary>Raised just before every pool return (spent frontier or flush), so trackers never hold a stale registration for an alive-but-pooled wave.</summary>
        public event Action Released;

        /// <summary>Starts a sweep from this transform's position, attributing damage to <paramref name="attackerId"/>, with the shooter's damage, reach and push multipliers; a negative push pulls toward the centre.</summary>
        public void Begin(Ships.Registry.ShipId attackerId, float damageScale = 1f, float radiusScale = 1f, float pushScale = 1f,
            Ships.Ship attacker = null, IShooter source = null, float enginesOutSeconds = 0f, Word? shotWord = null)
        {
            this.attackerId = attackerId;
            this.attacker = attacker;
            this.source = source;
            this.damageScale = Mathf.Max(0f, damageScale);
            this.radiusScale = Mathf.Max(0f, radiusScale);
            this.pushScale = pushScale;
            this.enginesOutSeconds = enginesOutSeconds;
            this.shotWord = shotWord;
            radius = 0f;
            resolved.Clear();
            swept.Clear();
            Begun?.Invoke();
        }

        private void FixedUpdate()
        {
            radius += expandSpeed * Time.fixedDeltaTime;
            Sweep();

            if (radius >= MaxRadius)
                ReturnToPoolImmediate();
        }

        /// <summary>Immediately returns this wave to its pool, ending the sweep (episode/scene flush).</summary>
        public void ReturnToPoolImmediate()
        {
            enginesOutSeconds = 0f;
            shotWord = null;
            Released?.Invoke();
            SimplePool<ConcussionWave>.Release(this);
        }

        private void Sweep()
        {
            var damageFalloff = Falloff(radius, MaxRadius, damageFalloffPower);
            var impulseFalloff = Falloff(radius, MaxRadius, impulseFalloffPower);

            // Already-swept inner colliders would crowd a fixed-size result and starve newly reached outer targets — regrow until the query fits.
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, sweepMask);
            while (hitCount == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, sweepMask);
            }

            for (var i = 0; i < hitCount; i++)
            {
                // The disc re-overlaps every swept collider each step; resolve each only once.
                if (!resolved.Add(buffer[i])) continue;
                if (!DamageableColliders.TryGet(buffer[i], out var target) || ProjectileBase.IsOthersOrdnance(target, source)) continue;
                // The decoy's trigger is its entire hull. Other hull triggers are broadphase volumes.
                if (buffer[i].isTrigger && (hullLayers & (1 << buffer[i].gameObject.layer)) != 0 && !(target as CloakDecoy)) continue;
                var ordnance = target as ProjectileBase;
                if ((ordnance && (ordnance.Dead || !ordnance.StruckByFire)) || !swept.Add(target)) continue;

                var hitPoint = buffer[i].ClosestPoint(transform.position);
                var along = OutwardDirection(hitPoint, target.gameObject.transform.position) * Mathf.Sign(pushScale);
                var hit = new DamageInfo(MaxDamage * damageFalloff, DamageKind.ConcussionWave, attackerId,
                    waveMass, along * expandSpeed, hitPoint, attacker: attacker);
                var hull = target as DamageController;
                var blocked = hull && hull.BlocksHitEffect(in hit);
                if (!blocked)
                    Push(buffer[i].attachedRigidbody, along, hitPoint, impulseFalloff * Mathf.Abs(pushScale));
                target.TakeDamage(in hit);
                if (attacker && shotWord is { } word) attacker.Words.Raise(word, hitPoint);
                if (!blocked && enginesOutSeconds > 0f && hull && hull.Ship &&
                    hull.Ship != attacker && (!attacker || hull.Ship.teamNumber != attacker.teamNumber))
                {
                    hull.Ship.Status.Apply(StatusEffect.EnginesOut, enginesOutSeconds);
                    if (attacker) attacker.Words.Raise(new Word("ENGINES OUT", StatusTint.Stalled), hitPoint);
                }
            }
        }

        // Blast center to hull point; a center inside the hull falls back to the target's position.
        private Vector3 OutwardDirection(Vector3 hitPoint, Vector3 targetPosition)
        {
            var planar = GamePlane.WorldDirToPlane(hitPoint - transform.position);
            if (planar.sqrMagnitude < 0.0001f)
                planar = GamePlane.WorldDirToPlane(targetPosition - transform.position);
            return planar.sqrMagnitude < 0.0001f
                ? GamePlane.PlaneDirToWorld(Vector2.up)
                : GamePlane.PlaneDirToWorld(planar.normalized);
        }

        private void Push(Rigidbody body, Vector3 along, Vector3 hitPoint, float falloff)
        {
            if (body && !body.isKinematic)
                body.AddForceAtPosition(along * (impulse * falloff), hitPoint, ForceMode.Impulse);
        }

        /// <summary>Damage/impulse scale at a frontier radius: 1 at the center, 0 at max radius, shaped by <paramref name="power"/>.</summary>
        internal static float Falloff(float radius, float maxRadius, float power)
        {
            return maxRadius <= 0f ? 0f : Mathf.Pow(Mathf.Clamp01(1f - radius / maxRadius), power);
        }
    }
}
