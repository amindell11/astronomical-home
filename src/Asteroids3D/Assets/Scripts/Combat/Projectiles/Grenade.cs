using Balance;
using System;
using Combat.Targeting;
using Damage;
using Ships.Damage;
using UnityEngine;
using Utils;
using Substrate;

namespace Combat.Projectiles
{
    /// <summary>
    /// Concussion charge flown as a reverse missile: launched at a fixed speed straight at its
    /// target point (clamped to <see cref="ProjectileBase.MaxDistance"/>), it coasts until stopping
    /// there takes <see cref="brakingThrust"/>, then burns to rest on that point. Being shot detonates it at once — the owner's fire included.
    /// Every other fuse waits for <see cref="armingTime"/> after launch: then it detonates on
    /// arrival (holding on the point if it got there first), on contact, or when a ship comes
    /// within <see cref="proximityRadius"/> — never the owner's hull. Detonation spawns a
    /// <see cref="ConcussionWave"/>; the charge itself never applies damage. A limpet charge has no
    /// proximity fuse: the first ship it touches, armed or not, carries it until the limpet fuse
    /// runs out. Design: arc #950.
    /// </summary>
    public class Grenade : Projectile<Grenade>, IDamageable, ITransientSpawner, IChargeFlight, ICarriedCharge, IDetonating
    {
        [Header("Charge")]
        [Stat, SerializeField, Min(0.01f)] private float launchSpeed = 40f;
        [Tooltip("Deceleration of the braking burn. The charge coasts until stopping on its point needs this much; a shorter throw burns from launch.")]
        [Stat, SerializeField, Min(0.01f)] internal float brakingThrust = 64f;

        [Header("Fuse")]
        [Tooltip("Seconds after launch before arrival, contact or proximity can detonate the charge; being shot always does.")]
        [Stat, SerializeField, Min(0f)] internal float armingTime = 0.6f;
        [Tooltip("An armed charge detonates when any ship but its owner's comes within this distance.")]
        [Stat, SerializeField, Min(0f)] internal float proximityRadius = 4f;

        [Header("Blast")]
        [Stat, SerializeField] private ConcussionWave wavePrefab;

        private Vector3 targetPoint;
        private Vector3 heading;
        private float coastDistance;
        private bool detonated;
        private float sinceLaunch;
        private int shipLayers;
        private float blastRadiusScale = 1f;
        private float blastPush = 1f;
        private float blastEnginesOut;
        private float limpetFuse;
        private Transform carrier;
        private Vector3 carriedAt;
        private float sinceStuck;
        private bool asteroidBomb;
        private float rockFuse;
        private Laser rockShardPrefab;
        private int rockMinShards;
        private int rockMaxShards;
        private float rockShardDamage;
        private Color rockShardTint;
        private float rockAttachRadius;
        private float rockBlastScale = 1f;
        private Asteroids.AsteroidDamage carriedRock;
        private int carriedRockEpoch;
        private bool embeddedInRock;

        private bool Armed => sinceLaunch >= armingTime;

        protected override DamageKind Kind => DamageKind.ConcussionWave;
        protected override bool TakesOwnerFire => true;

        public event Action<Vector3> OnDetonated;

        /// <summary>Announces the detonation's wave so whoever tracks this grenade tracks the wave too (<see cref="ITransientSpawner"/>).</summary>
        public event Action<MonoBehaviour, Action> Spawned;

        /// <summary>Where this charge comes to rest: the launch's target point, clamped to max range.</summary>
        public Vector3 TargetPoint => targetPoint;

        public float LaunchSpeed => launchSpeed;
        internal float ArmingRemaining => Mathf.Max(0f, armingTime - sinceLaunch);
        internal float RemainingFlightTime
        {
            get
            {
                var rem = Vector3.Dot(targetPoint - transform.position, heading);
                if (rem <= 0f) return 0f;
                var spd = rb ? Mathf.Max(Vector3.Dot(rb.linearVelocity, heading), launchSpeed * 0.25f) : launchSpeed;
                return rem / Mathf.Max(spd, 0.1f);
            }
        }

        /// <summary>The ship a limpet charge rides, null until it sticks.</summary>
        public Ships.Ship Carrier { get; private set; }

        /// <summary>0 when a limpet charge sticks, 1 as its fuse runs out.</summary>
        public float FuseProgress => embeddedInRock
            ? Mathf.Clamp01(sinceStuck / rockFuse)
            : carrier ? Mathf.Clamp01(sinceStuck / limpetFuse) : 0f;

        /// <summary>True while an Asteroid Bomb charge rides the rock it embedded in.</summary>
        public bool EmbeddedInRock => embeddedInRock;

        public float RockFuseProgress => embeddedInRock && rockFuse > 0f ? Mathf.Clamp01(sinceStuck / rockFuse) : 0f;
        public Vector3 CarriedRockCenter => carriedRock ? GamePlane.WorldPointOnPlane(carriedRock.transform.position) : transform.position;
        public float CarriedRockRadius => carriedRock ? Mathf.Max(0.5f, carriedRock.Radius) : 1f;

        /// <summary>True while the braking thrust is pushing on the charge.</summary>
        public bool Burning { get; private set; }

        /// <summary>Remaining distance at which the braking burn lights.</summary>
        public float BurnDistance => launchSpeed * launchSpeed / (2f * brakingThrust);

        /// <summary>0 at launch, 1 once the braking burn lights.</summary>
        public float CoastProgress => Burning || coastDistance <= 0f
            ? 1f
            : Mathf.Clamp01(1f - (Vector3.Dot(targetPoint - transform.position, heading) - BurnDistance) / coastDistance);

        /// <summary>Seconds from launch to rest <paramref name="distance"/> away: a coast, then the burn.</summary>
        public float FlightTime(float distance) => distance <= BurnDistance
            ? 2f * distance / launchSpeed
            : (distance + BurnDistance) / launchSpeed;

        /// <summary>Serialized-state read for hangar stat lines (evaluated on the prefab asset).</summary>
        public ConcussionWave WavePrefab => wavePrefab;

        /// <summary>Per-shot multiplier on the wave's reach, set by the launcher after launch; resets to 1 on pool return.</summary>
        public void SetBlastRadiusScale(float scale)
        {
            blastRadiusScale = Mathf.Max(0f, scale);
        }

        /// <summary>Per-shot multiplier on the wave's push, negative to pull, set by the launcher after launch; resets to 1 on pool return.</summary>
        public void SetBlastPush(float scale) => blastPush = scale;

        public void SetBlastEnginesOut(float seconds) => blastEnginesOut = seconds;

        public void Limpet(float fuse) => limpetFuse = fuse;

        /// <summary>
        /// The first asteroid this charge touches, or the nearest within <paramref name="attachRadius"/> when it would
        /// otherwise detonate, carries it for <paramref name="fuse"/> seconds, then shatters into radial shards.
        /// </summary>
        public void ArmAsteroidBomb(float fuse, float attachRadius, Laser shardPrefab, int minShards, int maxShards,
            float shardDamage, Color shardTint, float blastScale)
        {
            if (!shardPrefab)
                throw new ArgumentNullException(nameof(shardPrefab), "Asteroid Bomb needs its shard projectile prefab.");
            if (!(fuse > 0f))
                throw new ArgumentOutOfRangeException(nameof(fuse), fuse, "Asteroid Bomb fuse lasts a positive time.");
            asteroidBomb = true;
            rockFuse = fuse;
            rockShardPrefab = shardPrefab;
            rockMinShards = minShards;
            rockMaxShards = Mathf.Max(minShards, maxShards);
            rockShardDamage = shardDamage;
            rockShardTint = shardTint;
            rockAttachRadius = Mathf.Max(0f, attachRadius);
            rockBlastScale = Mathf.Max(0f, blastScale);
        }

        event Action IChargeFlight.Ended
        {
            add => ReturnedToPool += value;
            remove => ReturnedToPool -= value;
        }

        event Action ICarriedCharge.Ended
        {
            add => ReturnedToPool += value;
            remove => ReturnedToPool -= value;
        }

        protected override void Awake()
        {
            base.Awake();
            shipLayers = LayerIds.Mask(LayerIds.Ship);
            SimplePool<ConcussionWave>.Warm(wavePrefab);
            DamageableColliders.Register(this, GetComponentsInChildren<Collider>(true));
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            var origin = GamePlane.WorldPointToPlane(transform.position);
            var offset = GamePlane.WorldPointToPlane(targetPoint) - origin;
            var planarHeading = offset.sqrMagnitude > 0.0001f ? offset.normalized : GamePlane.WorldDirToPlane(direction).normalized;

            var flightDistance = Mathf.Min(offset.magnitude, maxDistance);
            heading = GamePlane.PlaneDirToWorld(planarHeading);
            this.targetPoint = GamePlane.PlanePointToWorld(origin + planarHeading * flightDistance);
            coastDistance = Mathf.Max(0f, flightDistance - BurnDistance);
            rb.linearVelocity = heading * launchSpeed;
            base.Launch(direction, targetPoint);
        }

        protected override void FixedUpdate()
        {
            if (StepDead()) return;

            if (embeddedInRock)
            {
                RideRock();
                return;
            }
            if (carrier)
            {
                Ride();
                return;
            }
            sinceLaunch += Time.fixedDeltaTime;
            var remaining = Vector3.Dot(targetPoint - transform.position, heading);
            var closingSpeed = Vector3.Dot(rb.linearVelocity, heading);
            var arrived = remaining <= 0f || closingSpeed <= 0f;
            var proximityFuse = Armed && (arrived || (limpetFuse <= 0f && ShipInProximity()));
            if (asteroidBomb && (arrived || proximityFuse) && TryFindNearbyRock(rockAttachRadius, out var nearbyRock))
            {
                Embed(nearbyRock);
                return;
            }
            if (proximityFuse)
            {
                Detonate();
                return;
            }

            if (arrived)
            {
                Burning = false;
                rb.linearVelocity = Vector3.zero;
            }
            else
            {
                var deceleration = BrakingDeceleration(closingSpeed, remaining, Time.fixedDeltaTime);
                Burning |= deceleration >= brakingThrust;
                if (Burning)
                    rb.AddForce(-heading * deceleration, ForceMode.Acceleration);
            }
            base.FixedUpdate();
        }

        // Discrete-step form of v²/2d, which stops about v·dt/2 short; re-solved each step it holds constant.
        internal static float BrakingDeceleration(float speed, float distance, float dt) =>
            speed * speed / (2f * distance + speed * dt);

        private bool ShipInProximity()
        {
            var buffer = PhysicsBuffers.GetColliderBuffer();
            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, proximityRadius, buffer, shipLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hitCount; i++)
                if (TryGetHitTarget(buffer[i], out _)) return true;
            return false;
        }

        private bool TryFindNearbyRock(float radius, out Asteroids.AsteroidDamage rock)
        {
            rock = null;
            if (radius <= 0f) return false;
            var buffer = PhysicsBuffers.GetColliderBuffer();
            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer,
                LayerIds.Mask(LayerIds.Asteroid), QueryTriggerInteraction.Ignore);
            var closest = float.PositiveInfinity;
            for (var i = 0; i < hitCount; i++)
            {
                if (!DamageableColliders.TryGet(buffer[i], out var target)) continue;
                var candidate = target as Asteroids.AsteroidDamage;
                if (!candidate || !candidate.gameObject.activeInHierarchy) continue;
                var distance = Vector3.Distance(candidate.transform.position, transform.position) - candidate.Radius;
                if (distance >= closest) continue;
                closest = distance;
                rock = candidate;
            }
            return rock;
        }

        protected override void OnHit(IDamageable other)
        {
            if (carrier || embeddedInRock) return;
            if (asteroidBomb)
            {
                var rock = other as Asteroids.AsteroidDamage;
                if (rock)
                {
                    Embed(rock);
                    return;
                }
            }
            if (limpetFuse > 0f && other is DamageController hull && hull.Ship)
            {
                Stick(hull);
                return;
            }
            if (!Armed && other is not Asteroids.FixedCover) return;
            RaiseHit(other);
            Detonate();
        }

        private void Stick(DamageController hull)
        {
            carrier = hull.transform;
            Carrier = hull.Ship;
            carriedAt = carrier.InverseTransformPoint(transform.position);
            Burning = false;
            rb.linearVelocity = Vector3.zero;
            Carrier.Lock.Carry(this);
        }

        private void Ride()
        {
            sinceStuck += Time.fixedDeltaTime;
            if (carrier.gameObject.activeInHierarchy)
            {
                var at = carrier.TransformPoint(carriedAt);
                transform.position = at;
                rb.position = at;
            }
            if (sinceStuck >= limpetFuse) Detonate();
        }

        private void Embed(Asteroids.AsteroidDamage rock)
        {
            carriedRock = rock;
            carriedRockEpoch = rock.SpawnEpoch;
            carrier = rock.transform;
            carriedAt = carrier.InverseTransformPoint(transform.position);
            embeddedInRock = true;
            sinceStuck = 0f;
            Burning = false;
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        private bool CarriedRockAlive => carriedRock && carrier && carrier.gameObject.activeInHierarchy
                                         && carriedRock.SpawnEpoch == carriedRockEpoch;

        // A rock broken under the charge sets it off where it rode.
        private void RideRock()
        {
            sinceStuck += Time.fixedDeltaTime;
            if (!CarriedRockAlive)
            {
                Detonate();
                return;
            }
            var at = carrier.TransformPoint(carriedAt);
            transform.position = at;
            rb.position = at;
            if (sinceStuck >= rockFuse) Detonate();
        }

        protected override void OnKilled()
        {
            Burning = false;
            carrier = null;
            Carrier = null;
            embeddedInRock = false;
            carriedRock = null;
        }

        public float TakeDamage(in DamageInfo hit)
        {
            if (Dead) return 0f;
            Detonate();
            return 0f;
        }

        private void Detonate()
        {
            if (detonated) return;
            detonated = true;

            var rockBlast = embeddedInRock && CarriedRockAlive;
            if (rockBlast) Shatter(carriedRock);

            var radiusScale = rockBlast ? blastRadiusScale * rockBlastScale : blastRadiusScale;
            var wave = SimplePool<ConcussionWave>.Get(wavePrefab, transform.position, Quaternion.identity);
            wave.Begin(Shooter?.Id ?? Ships.Registry.ShipId.Invalid, DamageScale, radiusScale, blastPush,
                AttackerShip, Shooter, blastEnginesOut, HitWord);
            Spawned?.Invoke(wave, wave.ReturnToPoolImmediate);

            OnDetonated?.Invoke(transform.position);
            Dispose();
        }

        private void Shatter(Asteroids.AsteroidDamage rock)
        {
            var center = GamePlane.WorldPointOnPlane(rock.transform.position);
            var rockRadius = Mathf.Max(0.5f, rock.Radius);
            var attackerId = Shooter?.Id ?? Ships.Registry.ShipId.Invalid;
            rock.TakeDamage(new DamageInfo(Mathf.Max(rock.MaxHealth * 10f, 1000f), DamageKind.ConcussionWave, attackerId,
                1f, Vector3.zero, center, attacker: AttackerShip));

            var count = Mathf.RoundToInt(Mathf.Lerp(rockMinShards, rockMaxShards, Mathf.InverseLerp(1.2f, 5.5f, rockRadius)));
            var offset = rockRadius + 0.6f;
            var damageScale = rockShardPrefab.Damage > 0f ? rockShardDamage / rockShardPrefab.Damage : 1f;
            var step = 360f / count;
            for (var i = 0; i < count; i++)
            {
                var dir = Quaternion.AngleAxis(step * i, GamePlane.Normal) * GamePlane.Right;
                var shard = SimplePool<Laser>.Get(rockShardPrefab, center + dir * offset, Quaternion.FromToRotation(Vector3.up, dir));
                shard.Initialize(Shooter);
                shard.SetDamageScale(damageScale);
                shard.Paint(rockShardTint);
                Spawned?.Invoke(shard, shard.ReturnToPoolImmediate);
                shard.Launch(dir, center + dir * shard.MaxDistance);
            }
        }

        protected override void OnReturnToPool()
        {
            detonated = false;
            Burning = false;
            sinceLaunch = 0f;
            blastRadiusScale = 1f;
            blastPush = 1f;
            blastEnginesOut = 0f;
            limpetFuse = 0f;
            carrier = null;
            Carrier = null;
            sinceStuck = 0f;
            asteroidBomb = false;
            rockFuse = 0f;
            rockShardPrefab = null;
            rockMinShards = 0;
            rockMaxShards = 0;
            rockShardDamage = 0f;
            rockShardTint = default;
            rockAttachRadius = 0f;
            rockBlastScale = 1f;
            carriedRock = null;
            carriedRockEpoch = 0;
            embeddedInRock = false;
            if (rb) rb.isKinematic = false;
        }
    }
}
