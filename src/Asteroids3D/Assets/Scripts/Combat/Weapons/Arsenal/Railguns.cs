using Asteroids;
using Balance;
using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Damage;
using UnityEngine;
using Substrate.Services.Projectiles;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate;

namespace Combat.Weapons.Arsenal
{
    /// <summary>
    /// Charged hitscan railgun (<see cref="ProjectileSpeed"/> 0 — AI gunners aim with no intercept lead).
    /// The beam is a capsule swept along the game plane that pierces: it strikes targets nearest-first,
    /// or with Deep strike held ships before asteroids and farthest-first within each group. Each kill's
    /// overkill (the return of <see cref="IDamageable.TakeDamage"/>) carries on to the next target until
    /// a survivor, or a collider that takes no damage, stops it. While it holds any
    /// charge it cuts its ship's engines (<see cref="CutsEngines"/>), so a shot costs the shooter its mobility.
    /// Its cooldown is a recovery: no charge builds until it ends, and its end is the railgun's
    /// <see cref="IRecoveryReadout.Recovered"/>.
    /// </summary>
    public class Railguns : WeaponComponent, IRecoveryReadout
    {
        [Header("Beam")]
        [Tooltip("Damage the beam carries. It pierces: each target it kills passes the leftover damage on to the next one behind it.")]
        [Stat, SerializeField, Min(0f)] private float damage = 45f;
        [Tooltip("Max beam length.")]
        [Stat, SerializeField, Min(0f)] private float range = 60f;
        [Tooltip("Beam half-width: the beam strikes any collider within this distance of its line.")]
        [Stat, SerializeField, Min(0f)] private float beamRadius = 0.5f;
        [Tooltip("Impact speed the beam reports on hit; with impactMass it sets the momentum share and impact direction when the beam breaks an asteroid.")]
        [SerializeField, Min(0f)] private float impactSpeed = 120f;
        [Tooltip("Impact mass the beam reports on hit; with impactSpeed it sets how much momentum fragments take when the beam breaks an asteroid.")]
        [SerializeField, Min(0f)] private float impactMass = 0.05f;
        [Tooltip("Layers the beam can hit. -1 = Ship | Asteroid.")]
        [SerializeField] private LayerMask hitMask = -1;
        [Tooltip("Line drawn when this gun fires. The range glass keeps that beam up for the visual's fade, in seconds. A longer fade holds the beam on the glass longer.")]
        [SerializeField] private RailBeamVisual beamVisual;

        [Header("Deep Strike")]
        [SerializeField] private WeaponBehaviourMod deepStrike;

        [Header("AI Firing")]
        [Tooltip("Units an AI pilot with no temper, such as the matrix lane's weapon-pair shooters, holds from its target with this weapon mounted as its aim weapon. Raising it fights from farther out; lowering it closes in. A pilot with a temper ignores it and flies its squad ring.")]
        [Stat, SerializeField, Min(0f)] private float holdRange = 30f;
        [Tooltip("Max distance at which an AI gunner charges. Leaving it mid-charge aborts the shot.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 45f;
        [Tooltip("Max aim error (degrees) of the firing envelope. The AI's fire plan uses startAngle, breakAngle and commitPoint instead.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 2f;
        [Tooltip("Max aim error (degrees) at which an AI gunner starts a charge.")]
        [Stat, SerializeField, Range(0f, 180f)] private float startAngle = 10f;
        [Tooltip("Max aim error (degrees) an AI gunner allows before the commit point. Past it, the charge drops.")]
        [Stat, SerializeField, Range(0f, 180f)] private float breakAngle = 30f;
        [Tooltip("Charge fraction from which an AI gunner ignores its aim and line of sight and holds through to the shot at full. Leaving fireDistance still drops it.")]
        [Stat, SerializeField, Range(0f, 1f)] private float commitPoint = 2f / 3f;

        /// <summary>Raised per shot with the beam's world start and end points (for visuals).</summary>
        public event Action<Vector3, Vector3> OnBeamFired;

        /// <summary>Per beam hit: the point and what it struck, null when the collider takes no damage.</summary>
        public event Action<Vector3, IDamageable> Hit;

        /// <summary>With Deep strike held, the beam's first strike: the farthest ship, or the farthest rock when no ship is on the line.</summary>
        public event Action<Vector3> DeepStruck;

        [Header("Conditions")]
        [Stat, SerializeField] private ChargeTime charge;
        [Stat, SerializeField] private Cooldown cooldown;

        event Action IRecoveryReadout.Recovered
        {
            add => cooldown.OnCooldownReady += value;
            remove => cooldown.OnCooldownReady -= value;
        }

        public override ChargeTime Charge => charge;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { charge, cooldown };
        public float Damage => damage;
        public float BeamRange => range;
        public float BeamRadius => beamRadius;
        public bool DeepStrikeHeld => deepStrike && Behaviours.Holds(deepStrike);

        public override float ProjectileSpeed => 0f;

        public override float FireRange => fireDistance;
        public override float? HoldRange => holdRange;
        public override bool CutsEngines => charge.ChargePct > 0f;
        internal override float LineOfSightAngle => Mathf.Max(base.LineOfSightAngle, breakAngle);

        protected override void Awake()
        {
            base.Awake();
            if (!charge) charge = GetComponent<ChargeTime>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
            if (!beamVisual) beamVisual = GetComponent<RailBeamVisual>();
            if (!beamVisual)
                throw new InvalidOperationException($"{name} needs its beam visual.");
            if (hitMask == -1)
                hitMask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid);
        }

        private Vector3 lastTargetPoint;
        private bool hasTargetPoint;

        public override void HandleTrigger(in WeaponCommand cmd, IProjectileService projectiles)
        {
            lastTargetPoint = cmd.targetPoint;
            hasTargetPoint = true;
            // The cooldown is a recovery: no charge builds until it ends.
            if (Charge && Charge.HandleTrigger(cmd.held && cooldown.CanFire(), Time.fixedDeltaTime))
                Fire(cmd.targetPoint, projectiles);
        }

        public override void Reset()
        {
            base.Reset();
            hasTargetPoint = false;
        }

        // Hitscan: the registry is part of the uniform firing surface but there is never a projectile to track.
        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (!TrySpendFireConditions()) return null;

            FireBeam(targetPoint);
            InvokeOnFire();

            // Hitscan: there is no projectile to hand back.
            return null;
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        // The authored charge fires only when full, so releasing early aborts the shot.
        public override bool HoldTrigger(TargetingContext context)
        {
            if (context.distanceToTarget > fireDistance) return false;
            // Past the commit point the shot goes through cover: the beam breaks what blocks it.
            if (charge.ChargePct >= commitPoint) return true;
            var limit = charge.ChargePct <= 0f ? startAngle : breakAngle;
            return context.hasLineOfSight && context.angleToTarget <= limit;
        }

        internal float BaseDamage => damage * BaseShotDamageFactor;
        internal float StartAngle => startAngle;
        internal float BreakAngle => breakAngle;
        internal float CommitPoint => commitPoint;
        internal ChargeTime ChargeCondition => charge;
        internal Cooldown CooldownCondition => cooldown;

        internal float BeamFadeTime
        {
            get
            {
                if (!beamVisual)
                    throw new InvalidOperationException($"{name} needs its beam visual.");
                return beamVisual.FadeTime;
            }
        }

        private static RaycastHit[] beamHits = new RaycastHit[32];
        private static readonly IComparer<RaycastHit> nearestFirst =
            Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));
        private static readonly IComparer<RaycastHit> farthestFirst =
            Comparer<RaycastHit>.Create((a, b) => b.distance.CompareTo(a.distance));
        private static readonly HashSet<IDamageable> struck = new();

        /// <summary>Projected onto the beam's line; the full-range end on a clear path.</summary>
        public Vector3 FirstStrikePoint()
        {
            var origin = FireOrigin;
            var direction = hasTargetPoint ? AimedDirection(lastTargetPoint) : FireDirection;
            var count = CastBeam(origin, direction);
            var shooterBody = shooter?.Body;
            for (var i = 0; i < count; i++)
            {
                if (shooterBody && beamHits[i].rigidbody == shooterBody) continue;
                return OnBeamLine(origin, direction, StrikePoint(beamHits[i], origin));
            }
            return origin + direction * range;
        }

        private int CastBeam(Vector3 origin, Vector3 direction)
        {
            // A full buffer may have dropped the nearest hits, so grow it and cast again.
            int count;
            while ((count = Physics.SphereCastNonAlloc(origin, beamRadius, direction, beamHits, range, hitMask)) == beamHits.Length)
                beamHits = new RaycastHit[beamHits.Length * 2];
            // Deep strike cannot reach past opaque landmarks.
            var barrier = float.PositiveInfinity;
            for (var i = count - 1; i >= 0; i--)
            {
                if (!DamageableColliders.TryGet(beamHits[i].collider, out var target)) continue;
                if (target.LetsShotsPass) beamHits[i] = beamHits[--count];
                else if (target as FixedCover)
                    barrier = Mathf.Min(barrier, beamHits[i].distance);
            }
            for (var i = count - 1; i >= 0; i--)
                if (beamHits[i].distance > barrier)
                    beamHits[i] = beamHits[--count];
            if (DeepStrikeHeld)
            {
                // Trim beyond the farthest ship, else the farthest rock, so overkill stays inside the reverse beam.
                var shooterBody = shooter?.Body;
                var farthestTarget = -1f;
                var farthestRock = -1f;
                for (var i = 0; i < count; i++)
                {
                    if (shooterBody && beamHits[i].rigidbody == shooterBody) continue;
                    if (IsDeepStrikeAnchor(beamHits[i]))
                        farthestTarget = Mathf.Max(farthestTarget, beamHits[i].distance);
                    else if (DamageableColliders.TryGet(beamHits[i].collider, out var target) && target as AsteroidDamage)
                        farthestRock = Mathf.Max(farthestRock, beamHits[i].distance);
                }
                if (farthestTarget < 0f) farthestTarget = farthestRock;
                if (farthestTarget >= 0f)
                {
                    for (var i = count - 1; i >= 0; i--)
                        if (beamHits[i].distance > farthestTarget)
                            beamHits[i] = beamHits[--count];
                }
            }
            Array.Sort(beamHits, 0, count, DeepStrikeHeld ? farthestFirst : nearestFirst);
            return count;
        }

        private static bool IsDeepStrikeAnchor(RaycastHit hit)
        {
            if (!DamageableColliders.TryGet(hit.collider, out var target) || target == null) return false;
            return !(target as AsteroidDamage) && !(target as FixedCover);
        }

        // A collider already overlapping the sphere at the origin reports distance 0 and a zero point.
        private static Vector3 StrikePoint(in RaycastHit hit, Vector3 origin)
        {
            if (hit.distance > 0f) return hit.point;
            var mesh = hit.collider as MeshCollider;
            return mesh && !mesh.convex ? origin : hit.collider.ClosestPoint(origin);
        }

        private static Vector3 OnBeamLine(Vector3 origin, Vector3 direction, Vector3 point) =>
            origin + direction * Mathf.Max(0f, Vector3.Dot(point - origin, direction));

        private Vector3 AimedDirection(Vector3 targetPoint)
        {
            var trim = PlayerAimTrimYaw(targetPoint);
            return trim != 0f
                ? GamePlane.WorldDirOnPlane(Quaternion.AngleAxis(trim, GamePlane.Normal) * FireDirection)
                : FireDirection;
        }

        private void FireBeam(Vector3 targetPoint)
        {
            var origin = FireOrigin;
            var direction = AimedDirection(targetPoint);
            var deep = DeepStrikeHeld;
            Vector3? end = null;
            var count = CastBeam(origin, direction);

            // The beam starts inside the firing ship, so skip the shooter's own body.
            var shooterBody = shooter?.Body;
            var attackerId = shooter?.Id ?? Ships.Registry.ShipId.Invalid;
            var remaining = damage * ClaimShotDamageFactor(damage, out var shotWord);
            struck.Clear();
            for (var i = 0; i < count; i++)
            {
                var hit = beamHits[i];
                if (shooterBody && hit.rigidbody == shooterBody) continue;
                DamageableColliders.TryGet(hit.collider, out var damageable);
                if (damageable != null && !struck.Add(damageable)) continue;

                var point = StrikePoint(hit, origin);
                // First struck target: the farthest ship, or the farthest rock when the line holds no ship.
                if (deep && end == null)
                {
                    end = OnBeamLine(origin, direction, point);
                    DeepStruck?.Invoke(point);
                }
                remaining = damageable?.TakeDamage(new DamageInfo(remaining, DamageKind.Railgun, attackerId,
                    impactMass, direction * impactSpeed, point, attacker: shooter as Ships.Ship)) ?? 0f;
                if (damageable != null && shooter is Ships.Ship ship && ship && shotWord is { } word)
                    ship.Words.Raise(word, point);
                Hit?.Invoke(point, damageable);
                if (remaining > 0f) continue;

                end ??= OnBeamLine(origin, direction, point);
                break;
            }

            OnBeamFired?.Invoke(origin, end ?? origin + direction * range);
        }
    }
}
