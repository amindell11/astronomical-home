using System;
using Balance;
using Utils;
using Damage;
using Ships.Damage;
using Substrate;
using UnityEngine;
using Ships.Presentation;
using Ships.Status;

namespace Combat.Projectiles
{
    public class Laser : Projectile<Laser>, ITransientSpawner
    {
        private static readonly Word SuppressedWord = new("SUPPRESSED", StatusTint.Suppressed);

        [Header("Laser Properties")]
        [Stat, SerializeField] private float laserSpeed = 20f;

        private bool banks;
        private float bankedDamageScale = 1f;
        private Collider bankedOff;
        private bool intercepts;
        private SuppressingFire suppressing;
        private float speedScale = 1f;
        private float rangeScale = 1f;
        private float pierceMass;
        private IDamageable piercedRock;
        private FlakCloud flakPrefab;
        private float flakDistance;
        private float flakDuration;
        private float flakRadiusScale = 1f;

        public event Action<MonoBehaviour, Action> Spawned;
        public bool AirburstArmed { get; private set; }
        public event Action AirburstBurst;
        public void BurstAirburst() => AirburstBurst?.Invoke();
        public override float MaxDistance => base.MaxDistance * rangeScale;
        public float ShoveScale { get; private set; } = 1f;

        public void TuneFlight(float speed, float range, float shove, float maxPierceMass)
        {
            speedScale = speed;
            rangeScale = range;
            ShoveScale = shove;
            pierceMass = maxPierceMass;
        }

        public void ArmAirburst() => AirburstArmed = true;
        public void DisarmAirburst() => AirburstArmed = false;
        public void ArmFlak(FlakCloud prefab, float distance, float duration, float radiusScale = 1f)
        {
            flakPrefab = prefab;
            flakDistance = distance;
            flakDuration = duration;
            flakRadiusScale = radiusScale;
        }

        protected bool AlreadyPierced(IDamageable other) => other == piercedRock;
        protected bool IsFlak => flakPrefab;

        protected override void FixedUpdate()
        {
            if (flakPrefab && DistanceTraveled + rb.linearVelocity.magnitude * Time.fixedDeltaTime >= flakDistance)
            {
                if (SweepStep(Mathf.Max(0f, flakDistance - DistanceTraveled)) || Dead) return;
                transform.position = startPosition + rb.linearVelocity.normalized * flakDistance;
                BurstFlak();
                return;
            }
            base.FixedUpdate();
        }

        private void BurstFlak()
        {
            var cloud = SimplePool<FlakCloud>.Get(flakPrefab, transform.position, GamePlane.Rotation);
            cloud.Begin(Shooter, flakDuration, Damage * DamageScale, flakRadiusScale);
            Spawned?.Invoke(cloud, cloud.ReturnToPoolImmediate);
            ReturnToPoolImmediate();
        }

        protected override DamageKind Kind => DamageKind.Laser;

        public float LaserSpeed => laserSpeed;
        public bool HasBanked { get; private set; }
        public Color? Tint { get; private set; }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            var shooterVelocity = Shooter?.Velocity ?? Vector3.zero;
            var inheritAlong = Vector3.Project(shooterVelocity, direction);
            rb.linearVelocity = direction * (laserSpeed * speedScale) + inheritAlong;
            base.Launch(direction, targetPoint);
        }

        public override bool DeflectOutward(Vector3 origin, IShooter by, Color? tint)
        {
            if (Dead || !rb) return false;

            var outward = OutwardOnPlane(origin);
            var speed = Mathf.Max(rb.linearVelocity.magnitude, LaserSpeed);
            rb.linearVelocity = outward * speed;
            transform.rotation = GamePlane.PlanePose(GamePlane.Normal, outward);
            startPosition = transform.position;
            Initialize(by);
            if (tint.HasValue) Paint(tint.Value);
            return true;
        }

        /// <summary>The next asteroid this bolt meets turns it, unharmed, instead of stopping it; the turned bolt's damage scales by <paramref name="damageScale"/>.</summary>
        public void BankOnce(float damageScale)
        {
            banks = true;
            bankedDamageScale = damageScale;
        }

        public void Intercept() => intercepts = true;

        public void Paint(Color tint) => Tint = tint;

        protected override bool Intercepts => intercepts;

        public void Suppress(SuppressingFire fire) => suppressing = fire;

        protected override void OnHit(IDamageable other, Collider collider)
        {
            // The rock it banked off still touches it on the step it turns.
            if (collider == bankedOff || AlreadyPierced(other)) return;
            if (flakPrefab)
            {
                BurstFlak();
                return;
            }
            var body = collider.attachedRigidbody;
            if (pierceMass > 0f && other is Asteroids.AsteroidDamage && body && body.mass <= pierceMass)
            {
                pierceMass = 0f;
                piercedRock = other;
                RaiseHit(other);
                ApplyDirectDamage(other);
                return;
            }
            if (banks && other is not Asteroids.FixedCover && collider.gameObject.layer == LayerIds.Asteroid)
            {
                Bank(other, collider);
                return;
            }
            if (suppressing != null && other is DamageController hull && hull.Ship
                && !hull.BlocksHitEffect(BuildDirectHit())
                && suppressing.Strike(hull.Ship.Status, Time.fixedTime) && AttackerShip)
                AttackerShip.Words.Raise(SuppressedWord, hull.Ship.transform.position);
            base.OnHit(other, collider);
        }

        private void Bank(IDamageable struck, Collider rock)
        {
            var velocity = rb.linearVelocity;
            // Cast from clear of the rock: a bolt met by its trigger can already be inside.
            var line = new Ray(transform.position - velocity.normalized * (2f * rock.bounds.size.magnitude), velocity);
            // Only its edge brushed the rock; its line runs past.
            if (!rock.Raycast(line, out var face, float.PositiveInfinity)) return;

            banks = false;
            bankedOff = rock;
            var traveled = DistanceTraveled;
            var turned = Vector3.Reflect(velocity, GamePlane.WorldDirOnPlane(face.normal));
            rb.linearVelocity = turned;
            transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(velocity, turned, GamePlane.Normal), GamePlane.Normal)
                                 * transform.rotation;
            // The range cap measures from the start point, so move it to keep the path length.
            startPosition = transform.position - turned.normalized * traveled;
            ScaleBaseDamage(bankedDamageScale);
            HasBanked = true;
            RaiseGlance(struck);
        }

        protected override void OnReturnToPool()
        {
            banks = false;
            bankedDamageScale = 1f;
            bankedOff = null;
            HasBanked = false;
            Tint = null;
            intercepts = false;
            suppressing = null;
            speedScale = rangeScale = ShoveScale = 1f;
            pierceMass = 0f;
            piercedRock = null;
            flakPrefab = null;
            flakRadiusScale = 1f;
            AirburstArmed = false;
        }
    }
}
