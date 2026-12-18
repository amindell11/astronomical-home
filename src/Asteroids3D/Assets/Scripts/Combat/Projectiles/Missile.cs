using Balance;
using System;
using System.Collections.Generic;
using Combat.Targeting;
using Damage;
using Movement;
using Ships.Damage;
using Ships.Status;
using UnityEngine;
using Utils;
using Substrate;
using Ships.Presentation;

namespace Combat.Projectiles
{
    [RequireComponent(typeof(KinematicsPoller))]
    public class Missile : Projectile<Missile>, IDamageable, ITrackingMissile
    {
        private static readonly Word JammedWord = new("JAMMED", StatusTint.Jammed);

        [Header("Homing")]
        [Stat, SerializeField] private float homingSpeed    = 15f;
        [Stat, SerializeField] private float homingTurnRate = 90f;
        [Tooltip("Full width (degrees) of the cone around the nose; a target outside it or behind an asteroid is lost until it returns, except while a launch hold remains.")]
        [Stat, SerializeField] internal float seekerConeAngle = 140f;
        [Tooltip("Radius of the hitbox capsule in world units: how far off the missile's centreline a shot or ship still hits it.")]
        [Stat, SerializeField] internal float hitboxRadius = 0.3f;

        [Header("Explosion")]
        [Stat, SerializeField] internal float explosionRadius = 3f;
        [Stat, SerializeField] private float splashDamage    = 5f;
        [SerializeField] private LayerMask damageLayerMask = -1;

        [Header("Motion")]
        [Stat, SerializeField] private float initialSpeed = 15f;
        [Stat, SerializeField] private float acceleration = 40f;

        [Header("Lifetime")]
        [Stat, SerializeField] private float maxLifetime = 4f;

        internal Transform target;
        private Transform lockedPoint;
        private Func<Vector3> wire;
        private float jamSeconds;
        private LockChannel lockedChannel;
        private float holdLeft;
        private KinematicsPoller kinematicsPoller;
        private Vector2 prevLosDir;
        private bool hasLos;
        private float aliveTime;
        private readonly HashSet<IDamageable> splashed = new();

        public bool IsTracking => target;
        public bool IsWired => wire != null;

        public Kinematics Kinematics => kinematicsPoller.Kinematics;

        public event Action TrackingChanged;

        public void SetTarget(ITargetable tgt, float holdFor)
        {
            holdLeft = holdFor;
            lockedPoint = tgt.TargetPoint;
            lockedChannel = tgt.Lock;
            lockedChannel.Concealed += Forget;
            Track();
        }

        /// <summary>Steers at the point <paramref name="aimPoint"/> reads each step, in place of a lock.</summary>
        public void Wire(Func<Vector3> aimPoint)
        {
            wire = aimPoint;
            TrackingChanged?.Invoke();
        }

        public void Jam(float seconds) => jamSeconds = seconds;

        private void Track()
        {
            target = lockedPoint;
            hasLos = false;
            lockedChannel.AddTracker(this);
            TrackingChanged?.Invoke();
        }

        protected override DamageKind Kind => DamageKind.Missile;

        protected override bool DirectHitBypassesShield => true;

        public float SplashDamage => splashDamage;

        /// <summary>
        /// Configures range/lifetime at spawn (missile variants / tuning). <paramref name="maxDistance"/>
        /// is the inherited <see cref="ProjectileBase"/> travel cap; <paramref name="maxLifetime"/> is
        /// the missile's self-destruct timeout.
        /// </summary>
        public void Configure(float maxDistance, float maxLifetime)
        {
            this.maxDistance = maxDistance;
            this.maxLifetime = maxLifetime;
        }
        public float NormalizedSpeed => rb && homingSpeed > 0f
            ? Mathf.Clamp01(rb.linearVelocity.magnitude / homingSpeed)
            : 0f;

        public float Reach
        {
            get
            {
                var rampTime = Mathf.Clamp((homingSpeed - initialSpeed) / acceleration, 0f, maxLifetime);
                var flight = initialSpeed * rampTime + 0.5f * acceleration * rampTime * rampTime
                             + homingSpeed * (maxLifetime - rampTime);
                return Mathf.Min(maxDistance, flight);
            }
        }

        internal const float NavGain = 4f;
        internal float InitialSpeed => initialSpeed;
        internal float Acceleration => acceleration;
        internal float HomingSpeed => homingSpeed;
        internal float HomingTurnRate => homingTurnRate;
        internal float MaxLifetime => maxLifetime;

        public event Action<Vector3> OnDetonated;

        protected override void Awake()
        {
            base.Awake();
            kinematicsPoller = GetComponent<KinematicsPoller>();
            if (!kinematicsPoller) kinematicsPoller = gameObject.AddComponent<KinematicsPoller>();
            if (damageLayerMask == -1)
                damageLayerMask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);

            // Unity scales a Y-axis capsule's radius by the larger of the root's X and Z scales.
            var scale = transform.lossyScale;
            GetComponent<CapsuleCollider>().radius = hitboxRadius / Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            DamageableColliders.Register(this, GetComponentsInChildren<Collider>(true));
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        public override void Initialize(IShooter shooter)
        {
            base.Initialize(shooter);
            if (!rb) return;
            rb.maxLinearVelocity = homingSpeed;
        }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {            
            var aim = GamePlane.WorldDirToPlane(direction);
            var shooterVelocity = GamePlane.WorldDirToPlane(Shooter?.Velocity ?? Vector3.zero);
            var inheritedAlongAim = Mathf.Max(0f, Vector2.Dot(shooterVelocity, aim));
            rb.linearVelocity = GamePlane.PlaneDirToWorld(aim * (initialSpeed + inheritedAlongAim));
            base.Launch(direction, targetPoint);
        }

        public override bool DeflectOutward(Vector3 origin, IShooter by, Color? tint)
        {
            if (Dead || !rb) return false;

            var outward = OutwardOnPlane(origin);
            var speed = Mathf.Max(rb.linearVelocity.magnitude, 24f);
            rb.maxLinearVelocity = Mathf.Max(rb.maxLinearVelocity, speed);
            rb.linearVelocity = outward * speed;
            Kill(0.28f);
            return true;
        }

        protected override void FixedUpdate()
        {
            if (StepDead()) return;

            base.FixedUpdate();

            aliveTime += Time.fixedDeltaTime;
            if (aliveTime >= maxLifetime)
            {
                Explode(null);
                Dispose();
                return;
            }

            holdLeft = Mathf.Max(0f, holdLeft - Time.fixedDeltaTime);
            var kin = kinematicsPoller.Kinematics;
            if (target && holdLeft <= 0f && !CanSee(kin, target)) LoseTrack();
            else if (!target && lockedPoint && CanSee(kin, lockedPoint)) Track();
            var desiredDir = GetDesiredDirection(kin);

            ApplyTurn(kin.Forward, desiredDir);
            ApplyVelocitySteering(desiredDir);
        }

        private bool CanSee(in Kinematics kin, Transform point) =>
            TargetingMath.AngleTo(kin, GamePlane.WorldPointToPlane(point.position)) <= seekerConeAngle * 0.5f
            && TargetingMath.HasLineOfSight(kin, point.position);

        private void LoseTrack()
        {
            target = null;
            lockedChannel.RemoveTracker(this);
            TrackingChanged?.Invoke();
        }

        private void Forget()
        {
            if (target) LoseTrack();
            lockedChannel.Concealed -= Forget;
            lockedChannel = null;
            lockedPoint = null;
        }

        private Vector2 GetDesiredDirection(Kinematics kin)
        {
            if (wire != null)
            {
                var toAim = GamePlane.WorldDirToPlane(wire() - transform.position);
                return toAim.sqrMagnitude < 0.01f ? kin.Forward : toAim.normalized;
            }
            if (!target) return kin.Forward;

            var toTarget = GamePlane.WorldDirToPlane(target.position - transform.position);
            if (toTarget.sqrMagnitude < 0.01f) return kin.Forward;

            var losDir = toTarget.normalized;

            // Need 2 frames to compute LOS rate — first frame uses pure pursuit
            if (!hasLos)
            {
                prevLosDir = losDir;
                hasLos = true;
                return losDir;
            }

            // LOS rotation rate via 2D cross product (z-component)
            var losRate = (prevLosDir.x * losDir.y - prevLosDir.y * losDir.x) / Time.fixedDeltaTime;
            prevLosDir = losDir;

            // PN: lateral acceleration = N * speed * LOS_rate
            var speed = kin.Speed > 0.1f ? kin.Speed : homingSpeed;
            var accelCmd = NavGain * speed * losRate;

            // Convert to desired direction: current heading + lateral correction
            var lateral = new Vector2(-kin.Forward.y, kin.Forward.x);
            var desired = kin.Forward * speed + lateral * accelCmd * Time.fixedDeltaTime;
            return desired.sqrMagnitude > 0.01f ? desired.normalized : kin.Forward;
        }

        private void ApplyTurn(Vector2 currentDir, Vector2 desiredDir)
        {
            var maxTurnThisStep = homingTurnRate * Time.fixedDeltaTime;
            var signedAngle = Vector2.SignedAngle(currentDir, desiredDir);
            var clampedTurn = Mathf.Clamp(signedAngle, -maxTurnThisStep, maxTurnThisStep);

            if (Mathf.Abs(clampedTurn) > 0.01f)
                transform.rotation = Quaternion.AngleAxis(clampedTurn, GamePlane.Normal) * transform.rotation;
        }

        private void ApplyVelocitySteering(Vector2 desiredDir)
        {
            var desiredVelocity = GamePlane.PlaneDirToWorld(desiredDir * homingSpeed);
            var maxTurnRad = homingTurnRate * Mathf.Deg2Rad * Time.fixedDeltaTime;
            var maxAccelThisStep = acceleration * Time.fixedDeltaTime;

            rb.linearVelocity = Vector3.RotateTowards(rb.linearVelocity, desiredVelocity, maxTurnRad, maxAccelThisStep);

            if (rb.linearVelocity.magnitude > homingSpeed)
                rb.linearVelocity = rb.linearVelocity.normalized * homingSpeed;
        }

        protected override void OnHit(IDamageable other)
        {
            if (jamSeconds > 0f && other is DamageController hull && hull.Ship && !hull.BlocksHitEffect(BuildDirectHit()))
            {
                hull.Ship.Status.Apply(StatusEffect.WeaponsJammed, jamSeconds);
                if (AttackerShip) AttackerShip.Words.Raise(JammedWord, hull.Ship.transform.position);
            }
            Explode(other);
            base.OnHit(other);
        }

        protected override void OnKilled()
        {
            if (lockedChannel != null) Forget();
            if (wire == null) return;
            wire = null;
            TrackingChanged?.Invoke();
        }

        public float TakeDamage(in DamageInfo hit)
        {
            if (Dead) return 0f;
            Explode(null);
            Dispose();
            return 0f;
        }

        private void ApplySplashDamage(Vector3 pos, float radius, int layerMask, IDamageable directHitTarget)
        {
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            var hitCount = Physics.OverlapSphereNonAlloc(pos, radius, buffer, layerMask);
            var velocity = rb ? rb.linearVelocity : Vector3.zero;
            var attackerId = Shooter?.Id ?? Ships.Registry.ShipId.Invalid;
            splashed.Clear();
            for (var i = 0; i < hitCount; i++)
            {
                if (!DamageableColliders.TryGet(buffer[i], out var obj) || obj == directHitTarget || IsFriendly(obj)
                    || !splashed.Add(obj)) continue;

                obj.TakeDamage(new DamageInfo(splashDamage * DamageScale, DamageKind.Missile, attackerId,
                    mass, velocity, buffer[i].ClosestPoint(transform.position), attacker: AttackerShip));
            }
        }

        private void Explode(IDamageable directHitTarget)
        {
            ApplySplashDamage(transform.position, explosionRadius, damageLayerMask, directHitTarget);
            OnDetonated?.Invoke(transform.position);
        }

        protected override void OnReturnToPool()
        {
            if (lockedChannel != null)
            {
                lockedChannel.Concealed -= Forget;
                lockedChannel.RemoveTracker(this);
            }
            lockedChannel = null;
            lockedPoint = null;
            wire = null;
            jamSeconds = 0f;
            target = null;
            holdLeft = 0f;
            hasLos = false;
            aliveTime = 0f;
        }
    }
} 
