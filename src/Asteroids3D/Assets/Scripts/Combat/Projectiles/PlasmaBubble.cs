using Damage;
using Substrate;
using UnityEngine;

namespace Combat.Projectiles
{
    /// <summary>A slow, oversized plasma orb that drifts and lingers in space until it pops on contact or times out.</summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class PlasmaBubble : Projectile<PlasmaBubble>
    {
        [Header("Plasma Bubble")]
        [Tooltip("Launch speed in metres per second along the aim. Low values let bubbles hang in lanes; around 5 to 10 reads as drifting rather than shooting.")]
        [SerializeField, Min(0f)] private float bubbleSpeed = 7.5f;
        [Tooltip("Fraction of the shooter's velocity the bubble keeps at launch. Higher makes strafing paint wider sweeping curtains; 0 fires every bubble straight from the nose.")]
        [SerializeField, Range(0f, 1f)] private float inheritVelocity = 0.35f;
        [Tooltip("Linear damping on the bubble's body. Higher slows bubbles sooner so they hang where fired; 0 keeps them drifting at launch speed.")]
        [SerializeField, Min(0f)] private float bubbleDrag = 0.55f;
        [Tooltip("Seconds a bubble lingers before it fades out unpopped. Longer fills corridors for more time.")]
        [SerializeField, Min(0.1f)] private float bubbleLifetime = 3.4f;

        private SphereCollider hitbox;
        private float age;

        public float Age => age;
        public float Lifetime => bubbleLifetime;
        public float Radius => hitbox.radius;
        protected override DamageKind Kind => DamageKind.Laser;

        protected override void Awake()
        {
            base.Awake();
            hitbox = GetComponent<SphereCollider>();
        }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            var shooterVelocity = Shooter?.Velocity ?? Vector3.zero;
            rb.linearDamping = bubbleDrag;
            rb.linearVelocity = direction * bubbleSpeed + Vector3.ProjectOnPlane(shooterVelocity, GamePlane.Normal) * inheritVelocity;
            age = 0f;
            base.Launch(direction, targetPoint);
        }

        protected override void FixedUpdate()
        {
            if (StepDead()) return;
            age += Time.fixedDeltaTime;
            if (age >= bubbleLifetime)
            {
                Dispose();
                return;
            }
            base.FixedUpdate();
        }

        protected override void OnReturnToPool() => age = 0f;
    }
}
