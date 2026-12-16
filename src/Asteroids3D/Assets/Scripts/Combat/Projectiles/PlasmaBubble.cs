using Balance;
using Damage;
using Ships;
using Ships.Damage;
using Substrate;
using UnityEngine;

namespace Combat.Projectiles
{
    /// <summary>
    /// A slow, oversized plasma orb that glides down a lane and curves toward a nearby enemy ship
    /// until it pops on contact or times out.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class PlasmaBubble : Projectile<PlasmaBubble>
    {
        [Header("Plasma Bubble")]
        [Tooltip("Launch speed in metres per second along the aim. Around 8 to 10 reads as a steady glide; lower stalls the bubble, higher turns it into a shot.")]
        [Stat, SerializeField, Min(0f)] private float bubbleSpeed = 8.5f;
        [Tooltip("Fraction of the shooter's velocity the bubble keeps at launch. Higher makes strafing paint wider sweeping curtains; 0 fires every bubble straight from the nose.")]
        [Stat, SerializeField, Range(0f, 1f)] private float inheritVelocity = 0.35f;
        [Tooltip("Linear damping while the bubble is not curving toward a ship. Higher stalls it in the lane; around 0.2 lets it keep gliding. Seeking turns this off.")]
        [Stat, SerializeField, Min(0f)] private float bubbleDrag = 0.22f;
        [Tooltip("Seconds a bubble lingers before it fades out unpopped. Longer fills corridors for more time.")]
        [Stat, SerializeField, Min(0.1f)] private float bubbleLifetime = 3.4f;
        [Tooltip("Distance in metres at which a drifting bubble wakes and curves toward the closest enemy ship. Larger pulls bubbles off their lane from farther away; 0 never seeks.")]
        [Stat, SerializeField, Min(0f)] private float seekRadius = 7.5f;
        [Tooltip("Planar acceleration in metres per second squared pulling a seeking bubble toward its target ship. Higher snaps the curve; lower lets it drift past.")]
        [Stat, SerializeField, Min(0f)] private float seekAccel = 18f;
        [Tooltip("Top planar speed in metres per second while a bubble is curving toward a ship. Higher closes the gap faster; lower keeps the approach lazy.")]
        [Stat, SerializeField, Min(0f)] private float maxSeekSpeed = 13.5f;

        private readonly Collider[] seekBuffer = new Collider[32];
        private SphereCollider hitbox;
        private float age;

        public float Age => age;
        public float Lifetime => bubbleLifetime;
        public float Radius => hitbox.radius;
        public bool Seeking { get; private set; }
        protected override DamageKind Kind => DamageKind.Laser;

        protected override void Awake()
        {
            base.Awake();
            hitbox = GetComponent<SphereCollider>();
        }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            var shooterComponent = Shooter as Component;
            var shooterVelocity = shooterComponent ? Shooter.Velocity : Vector3.zero;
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

            Steer(Time.fixedDeltaTime);
            base.FixedUpdate();
        }

        protected override void OnReturnToPool()
        {
            age = 0f;
            Seeking = false;
        }

        private void Steer(float dt)
        {
            var target = ClosestEnemy();
            if (!target)
            {
                Seeking = false;
                rb.linearDamping = bubbleDrag;
                return;
            }

            Seeking = true;
            rb.linearDamping = 0f;
            var to = GamePlane.WorldDirToPlane(target.transform.position - transform.position);
            if (to.sqrMagnitude < 0.0001f) return;
            var planar = GamePlane.WorldDirToPlane(rb.linearVelocity);
            planar += to.normalized * (seekAccel * dt);
            var speed = planar.magnitude;
            if (speed > maxSeekSpeed)
                planar *= maxSeekSpeed / speed;
            rb.linearVelocity = GamePlane.PlaneDirToWorld(planar);
        }

        private Ship ClosestEnemy()
        {
            var count = Physics.OverlapSphereNonAlloc(transform.position, seekRadius, seekBuffer,
                LayerIds.Mask(LayerIds.Ship), QueryTriggerInteraction.Collide);
            var owner = Shooter as Ship;
            Ship closest = null;
            var bestSqr = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                if (!DamageableColliders.TryGet(seekBuffer[i], out var hit)) continue;
                var hull = hit as DamageController;
                if (!hull || !hull.Ship) continue;
                var ship = hull.Ship;
                if (!ship.gameObject.activeInHierarchy) continue;
                if (ship.Damage && ship.Damage.Health != null && ship.Damage.Health.CurrentValue <= 0f) continue;
                if (owner)
                {
                    if (ship == owner || ship.teamNumber == owner.teamNumber) continue;
                }
                else
                {
                    var shooterComponent = Shooter as Component;
                    if (shooterComponent && Shooter.Body && ship.Body == Shooter.Body) continue;
                }

                var offset = ship.transform.position - transform.position;
                var sqr = offset.sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                closest = ship;
            }
            return closest;
        }
    }
}
