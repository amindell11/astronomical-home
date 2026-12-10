using System;
using Asteroids.Fragnetics;
using Damage;
using Ships;
using UnityEngine;
using Substrate;

namespace Asteroids
{
    [RequireComponent(typeof(AsteroidController))]
    public sealed class AsteroidDamage : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField]
        [Tooltip("Base health per unit volume. Total health = volume * this value.")]
        private float healthPerUnitVolume = 10f;

        private AsteroidController controller;
        private bool isDestroyed;
        private CollisionDamageLaw law;
        private Ship thrower;
        private Ship harpoonThrower;
        private float harpoonThrowEndsAt = float.NegativeInfinity;
        private float harpoonThrowMultiplier = 1f;

        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public int SpawnEpoch => controller.SpawnEpoch;
        public float Radius => controller.Radius;
        internal float HealthPerUnitVolume => healthPerUnitVolume;
        public event Action<Vector3> OnHit;
        public event Action Thrown;

        private void Awake()
        {
            controller = GetComponent<AsteroidController>();
            DamageableColliders.Register(this, GetComponents<MeshCollider>());
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        public void Initialize(float volume, CollisionDamageLaw law)
        {
            isDestroyed = false;
            this.law = law;
            thrower = null;
            harpoonThrower = null;
            harpoonThrowEndsAt = float.NegativeInfinity;
            harpoonThrowMultiplier = 1f;
            MaxHealth = volume * healthPerUnitVolume;
            Health = MaxHealth;
        }

        public void ResetDamage(float volume)
        {
            isDestroyed = false;
            harpoonThrower = null;
            harpoonThrowEndsAt = float.NegativeInfinity;
            harpoonThrowMultiplier = 1f;
            MaxHealth = volume * healthPerUnitVolume;
            Health = MaxHealth;
        }

        /// <summary>
        /// Restores persisted damage on reload: sets remaining health to the
        /// given fraction of max (deterministic field override overlay).
        /// </summary>
        public void ApplyHealthFraction(float fraction)
        {
            Health = MaxHealth * Mathf.Clamp01(fraction);
        }

        public float TakeDamage(in DamageInfo hit)
        {
            if (!controller) return 0f;
            // Already broken up: a later hit in the same step passes straight through.
            if (isDestroyed) return hit.Amount;

            OnHit?.Invoke(hit.HitPoint);
            Health -= hit.Amount;
            if (Health > 0f) return 0f;

            isDestroyed = true;
            var shrapnel = hit.Attacker && hit.Attacker.ShrapnelRocks.Held ? hit.Attacker : null;
            controller.HandleDestroyed(new HitData(hit.HitMass, hit.HitVelocity, hit.HitPoint), shrapnel);
            return -Health;
        }

        /// <summary>Marks this fragment as thrown by <paramref name="ship"/>'s Shrapnel rocks.</summary>
        public void ThrownBy(Ship ship)
        {
            thrower = ship;
            Thrown?.Invoke();
        }

        public void MarkHarpoonThrown(Ship attacker, float seconds, float multiplier = 1f)
        {
            if (!(seconds > 0f))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Harpoon throw credit lasts a positive time.");
            if (multiplier < 1f)
                throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "Harpoon throw multiplier must be at least 1.");
            harpoonThrower = attacker;
            harpoonThrowEndsAt = Time.fixedTime + seconds;
            harpoonThrowMultiplier = multiplier;
        }

        public void HandleCollision(Collision collision)
        {
            if (!controller) return;
            if (!CollisionDamageLaw.TryShipContact(collision, out var damageable, out var deltaV)) return;
            var harpoonHit = harpoonThrower && Time.fixedTime < harpoonThrowEndsAt && damageable != (IDamageable)harpoonThrower.Damage;
            var damage = DamageTo(damageable, deltaV, harpoonHit ? harpoonThrowMultiplier : 1f);
            if (damage <= 0f) return;

            var hit = harpoonHit
                ? new DamageInfo(damage, DamageKind.HarpoonSlam, harpoonThrower.Id, controller.Mass,
                    controller.Rb.linearVelocity, collision.GetContact(0).point, attacker: harpoonThrower)
                : CollisionDamageLaw.Hit(damageable, damage, DamageKind.Collision,
                    controller.Mass, controller.Rb.linearVelocity, collision.GetContact(0).point);
            damageable.TakeDamage(hit);
        }

        internal float CalcDamage(float deltaV) => law.Damage(deltaV);

        internal float DamageTo(IDamageable struck, float deltaV, float extraMultiplier = 1f)
        {
            var multiplier = thrower && struck != (IDamageable)thrower.Damage
                ? thrower.ShrapnelRocks.EnemyDamageScale
                : 1f;
            return law.DamageTo(struck, deltaV, multiplier * extraMultiplier);
        }
    }
}
