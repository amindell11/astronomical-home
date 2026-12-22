using Balance;
using System;
using Damage;
using UnityEngine;
using Utils;
using Substrate;
using Ships.Presentation;

namespace Combat.Projectiles
{
    public abstract class ProjectileBase : MonoBehaviour
    {
        [Header("Base Projectile Settings")]
        [Stat, SerializeField] protected float damage      = 10f;
        [Stat, SerializeField] protected float maxDistance = 50f;
        [SerializeField] protected float mass        = 0.1f;

        protected internal Rigidbody rb;
        protected Vector3 startPosition;

        public IShooter Shooter { get; private set; }
        protected abstract DamageKind Kind { get; }
        public float Damage => damage;
        public virtual float FullDamage => damage * DamageScale;
        public virtual float MaxDistance => maxDistance;
        public float DistanceTraveled => Vector3.Distance(startPosition, transform.position);

        public event Action Launched;
        public event Action<Vector3, IDamageable> Hit;
        public event Action ReturnedToPool;
        public event Action Killed;

        public bool Dead { get; private set; }

        private float fizzleSeconds;
        private float sinceDeath;

        public virtual void Initialize(IShooter shooter)
        {
            Shooter = shooter;
        }

        public virtual bool DeflectOutward(Vector3 origin, IShooter by, Color? tint = null) => false;

        protected Vector3 OutwardOnPlane(Vector3 origin)
        {
            var outward = GamePlane.WorldDirOnPlane(transform.position - origin);
            if (outward.sqrMagnitude > 1e-8f) return outward.normalized;
            if (rb)
            {
                outward = GamePlane.WorldDirOnPlane(-rb.linearVelocity);
                if (outward.sqrMagnitude > 1e-8f) return outward.normalized;
            }

            outward = GamePlane.WorldDirOnPlane(transform.up);
            return outward.sqrMagnitude > 1e-8f ? outward.normalized : GamePlane.Forward;
        }

        protected virtual void Awake()
        {
            rb = GetComponent<Rigidbody>();
        }

        protected virtual void OnEnable()
        {
            if (!rb) return;
            rb.useGravity = false;
            rb.mass = mass;
        }

        /// <summary>Sends the projectile off along <paramref name="direction"/>; only self-steering projectiles read <paramref name="targetPoint"/>.</summary>
        public virtual void Launch(Vector3 direction, Vector3 targetPoint)
        {
            PlaneConstraints.ConstrainPosition(transform);
            startPosition = transform.position;
            RaiseLaunched();
        }

        protected virtual void Dispose()
        {
            ReturnToPool();
        }

        protected virtual void FixedUpdate()
        {
            PlaneConstraints.ConstrainPosition(transform);
            if (DistanceTraveled > MaxDistance)
            {
                Dispose();
                return;
            }

            SweepStep();
        }

        // Trigger-collider callbacks see only end-of-step overlaps; a fast shot can cross a thin target unseen.
        private void SweepStep() => SweepStep(rb.linearVelocity.magnitude * Time.fixedDeltaTime);

        protected bool SweepStep(float maxDistance)
        {
            var velocity = rb.linearVelocity;
            var speed = velocity.magnitude;
            if (speed <= 0f || maxDistance <= 0f) return false;

            var direction = velocity / speed;
            if (!rb.SweepTest(direction, out var hit, maxDistance, QueryTriggerInteraction.Collide)) return false;
            if (!TryGetHitTarget(hit.collider, out var target)) return false;

            transform.position += direction * hit.distance;
            OnHit(target, hit.collider);
            return true;
        }

        protected virtual void OnHit(IDamageable other, Collider collider) => OnHit(other);

        protected virtual void OnHit(IDamageable other)
        {
            RaiseHit(other);
            ApplyDirectDamage(other);
            Dispose();
        }

        protected void OnTriggerEnter(Collider other)
        {
            if (TryGetHitTarget(other, out var target)) OnHit(target, other);
        }

        protected bool TryGetHitTarget(Collider other, out IDamageable target)
        {
            if (Dead)
            {
                target = null;
                return false;
            }

            DamageableColliders.TryGet(other, out target);
            var shooterComponent = Shooter as Component;
            if (target == null || target.LetsShotsPass || !shooterComponent) return false;
            if (other.attachedRigidbody && other.attachedRigidbody == Shooter.Body) return false;
            var ordnance = target as ProjectileBase;
            if (ordnance && (ordnance.Dead || !ordnance.StruckByFire)) return false;
            if (!Intercepts && IsOthersOrdnance(target, Shooter)) return false;
            return !IsFriendly(target);
        }

        /// <summary>True when this shot strikes others' live ordnance (Point defence bolts).</summary>
        protected virtual bool Intercepts => false;

        internal virtual bool StruckByFire => true;

        /// <summary>Live ordnance is struck only by its own shooter or by an intercepting shot.</summary>
        public static bool IsOthersOrdnance(IDamageable target, IShooter by) => target is ProjectileBase p && p.Shooter != by;

        public void Kill(float fizzleSeconds)
        {
            if (fizzleSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(fizzleSeconds), fizzleSeconds, "Fizzle lasts a positive time.");
            if (Dead) return;

            Dead = true;
            this.fizzleSeconds = fizzleSeconds;
            sinceDeath = 0f;
            OnKilled();
            Killed?.Invoke();
        }

        protected virtual void OnKilled() { }

        protected bool StepDead()
        {
            if (!Dead) return false;

            sinceDeath += Time.fixedDeltaTime;
            PlaneConstraints.ConstrainPosition(transform);
            if (sinceDeath >= fizzleSeconds)
                ReturnToPoolImmediate();
            return true;
        }

        protected virtual void ResetState()
        {
            Dead = false;
            fizzleSeconds = 0f;
            sinceDeath = 0f;
            Shooter = null;
            damageScale = 1f;
            bonusDamageScale = 0f;
            hitWord = null;
            if (!rb) return;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Per-shot base and budgeted bonus multipliers set by the firing weapon; both reset on pool return.</summary>
        public void SetDamageScale(float scale, float bonusScale = 0f)
        {
            damageScale = Mathf.Max(0f, scale);
            bonusDamageScale = Mathf.Max(0f, bonusScale);
        }

        protected void ScaleBaseDamage(float factor) => damageScale *= Mathf.Max(0f, factor);

        internal float DamageScale => damageScale + bonusDamageScale;

        private float damageScale = 1f;
        private float bonusDamageScale;
        private Word? hitWord;

        protected Word? HitWord => hitWord;
        /// <summary>Where this shot hits, its shooter pops the word; cleared on pool return.</summary>
        public void PopOnHit(Word word) => hitWord = word;

        protected void ApplyDirectDamage(IDamageable other) => other?.TakeDamage(BuildDirectHit());

        protected DamageInfo BuildDirectHit() => new(damage * DamageScale, Kind,
            Shooter?.Id ?? Ships.Registry.ShipId.Invalid, mass, rb ? rb.linearVelocity : Vector3.zero,
            transform.position, DirectHitBypassesShield, AttackerShip);

        /// <summary>The shooter as a ship, whose passives ride its hits; null for a non-ship shooter.</summary>
        protected Ships.Ship AttackerShip => Shooter as Ships.Ship;

        protected virtual bool DirectHitBypassesShield => false;

        protected bool IsFriendly(IDamageable other)
        {
            if (other == null) return false;

            var shooterComponent = Shooter as Component;
            if (shooterComponent && other.gameObject == shooterComponent.gameObject) return true;

            return other is ProjectileBase { Shooter: not null } p && p.Shooter == Shooter && !p.TakesOwnerFire;
        }

        /// <summary>True for a projectile its own shooter's fire can hit (a charge the owner pops early).</summary>
        protected virtual bool TakesOwnerFire => false;

        /// <summary>Immediately returns this projectile to its pool with no detonation or hit effects (episode/scene flush).</summary>
        public void ReturnToPoolImmediate() => ReturnToPool();

        protected abstract void ReturnToPool();

        protected void RaiseReturnedToPool()
        {
            ReturnedToPool?.Invoke();
        }

        protected void RaiseHit(IDamageable other)
        {
            if (hitWord is { } word && AttackerShip) AttackerShip.Words.Raise(word, transform.position);
            RaiseGlance(other);
        }

        /// <summary>The hit's effects without its word, for a strike that deals no damage.</summary>
        protected void RaiseGlance(IDamageable other) => Hit?.Invoke(transform.position, other);

        private void RaiseLaunched()
        {
            Launched?.Invoke();
        }
    }
    
    public abstract class Projectile<TSelf> : ProjectileBase where TSelf : Projectile<TSelf>
    {
        protected sealed override void ReturnToPool()
        {
            // One physics step can deliver several death callbacks; honor only the first return per activation.
            if (!gameObject.activeSelf) return;
            OnReturnToPool();
            ResetState();
            RaiseReturnedToPool();
            SimplePool<TSelf>.Release((TSelf)this);
        }

        protected virtual void OnReturnToPool() { }
    }
}
