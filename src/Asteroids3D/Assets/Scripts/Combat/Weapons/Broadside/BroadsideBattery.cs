using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Ships;
using Ships.Registry;
using Substrate;
using Substrate.Services.Projectiles;
using UnityEngine;
using Utils;

namespace Combat.Weapons.Broadside
{
    /// <summary>
    /// Hull-mounted port and starboard flank cannon battery for the Bulwark elite.
    /// It finds a live hostile ship in either flank arc, locks a firing lane through a cancellable
    /// wind-up, then ripples slugs through <see cref="IProjectileService"/>.
    /// A stall or jam during the wind-up or the ripple cancels the lane and spends the full cooldown.
    /// Arc: https://github.com/amindell11/astronomical-home/issues/1765
    /// </summary>
    public sealed class BroadsideBattery : MonoBehaviour
    {
        private enum Phase { Idle, Telegraphing, Firing, Cooldown }

        private const int Port = -1;
        private const int Starboard = 1;

        [Tooltip("Required. Slug prefab fired from each muzzle; must inherit Laser so the shared laser pool can spawn it.")]
        [SerializeField] private Laser projectilePrefab;

        [Tooltip("Port muzzles, fired fore to aft during a port volley. Required; every entry must be assigned.")]
        [SerializeField] private Transform[] portMuzzles;

        [Tooltip("Starboard muzzles, fired fore to aft during a starboard volley. Required; every entry must be assigned.")]
        [SerializeField] private Transform[] starboardMuzzles;

        [Tooltip("World units from hull centre to a hostile ship that can start a volley. Floor is 1.")]
        [SerializeField, Min(1f)] private float triggerRange = 22f;

        [Tooltip("Half-width in degrees of each flank cone centred on port or starboard. 35 gives a 70-degree cone.")]
        [SerializeField, Range(5f, 80f)] private float flankHalfAngleDegrees = 35f;

        [Tooltip("Seconds the locked lane displays before the first slug fires. A stall during wind-up cancels the volley.")]
        [SerializeField, Min(0.05f)] private float telegraphSeconds = 0.7f;

        [Tooltip("Seconds between successive slugs in the ripple. Floor is 0.01.")]
        [SerializeField, Min(0.01f)] private float rippleInterval = 0.09f;

        [Tooltip("Seconds after a completed or cancelled volley before another lane can lock. Floor is 0.1.")]
        [SerializeField, Min(0.1f)] private float cooldownSeconds = 5.5f;

        [Tooltip("World-unit length of the locked telegraph lane from each muzzle along the flank. Floor is 1.")]
        [SerializeField, Min(1f)] private float telegraphLength = 28f;

        private Ship ship;
        private IProjectileService projectiles;
        private ShipRegistry registry;
        private bool initialized;
        private Phase phase;
        private float timer;
        private int flank;
        private int nextMuzzle;
        private Vector3 lockedWorldDir;

        public bool IsTelegraphing => phase == Phase.Telegraphing;
        public bool IsFiring => phase == Phase.Firing;
        public bool IsOnCooldown => phase == Phase.Cooldown;

        public float TelegraphProgress => phase == Phase.Telegraphing
            ? Mathf.Clamp01(1f - timer / telegraphSeconds)
            : 0f;

        public float TelegraphLength => telegraphLength;
        public Vector3 LockedWorldDirection => lockedWorldDir;
        public int ActiveSide => flank;

        public IReadOnlyList<Transform> ActiveMuzzles => flank switch
        {
            Port => portMuzzles ?? Array.Empty<Transform>(),
            Starboard => starboardMuzzles ?? Array.Empty<Transform>(),
            _ => Array.Empty<Transform>(),
        };

        internal int PortMuzzleCount => portMuzzles == null ? 0 : portMuzzles.Length;
        internal int StarboardMuzzleCount => starboardMuzzles == null ? 0 : starboardMuzzles.Length;

        private void Awake()
        {
            if (projectilePrefab)
                SimplePool<Laser>.Warm(projectilePrefab);
        }

        private void OnValidate() => ValidateSettings();

        internal void Initialize(Ship owner, IProjectileService projectileService)
        {
            if (!owner) throw new ArgumentNullException(nameof(owner));
            if (projectileService == null) throw new ArgumentNullException(nameof(projectileService));
            ValidateSettings();
            if (!projectilePrefab)
                throw new InvalidOperationException($"{nameof(BroadsideBattery)} on '{name}' has no slug prefab.");
            RequireMuzzles(portMuzzles, "port");
            RequireMuzzles(starboardMuzzles, "starboard");
            ship = owner;
            projectiles = projectileService;
            initialized = true;
        }

        internal void SetRegistry(ShipRegistry shipRegistry)
        {
            registry = shipRegistry ?? throw new ArgumentNullException(nameof(shipRegistry));
        }

        internal void ResetBattery()
        {
            ClearLane();
            phase = Phase.Idle;
            timer = 0f;
        }

        private void FixedUpdate()
        {
            if (!initialized || !ship) return;

            if ((phase is Phase.Telegraphing or Phase.Firing) && !ship.Status.CanFire)
            {
                EnterCooldown();
                return;
            }

            switch (phase)
            {
                case Phase.Cooldown:
                    timer -= Time.fixedDeltaTime;
                    if (timer <= 0f) phase = Phase.Idle;
                    return;
                case Phase.Idle:
                    TryAcquire();
                    return;
                case Phase.Telegraphing:
                    timer -= Time.fixedDeltaTime;
                    if (timer <= 0f) BeginVolley();
                    return;
                case Phase.Firing:
                    timer -= Time.fixedDeltaTime;
                    if (timer <= 0f) FireNext();
                    return;
            }
        }

        private void TryAcquire()
        {
            if (!ship.Status.CanFire || registry == null) return;

            var shipRight = GamePlane.WorldDirToPlane(ship.transform.right);
            if (shipRight.sqrMagnitude < 1e-6f) return;
            shipRight.Normalize();
            var cosThreshold = Mathf.Cos(flankHalfAngleDegrees * Mathf.Deg2Rad);
            var reachSq = triggerRange * triggerRange;

            Ship nearest = null;
            var nearestDistSq = float.PositiveInfinity;
            var nearestSide = 0;
            var nearestDir = Vector3.zero;

            foreach (var other in registry.ActiveShips)
            {
                if (!other || other == ship || !other.gameObject.activeInHierarchy) continue;
                if (!registry.IsHostile(ship.Id, other.Id) || other.Lock.IsConcealed) continue;

                var toTarget = other.Kinematics.pos - ship.Kinematics.pos;
                var distSq = toTarget.sqrMagnitude;
                if (distSq > reachSq || distSq < 1e-8f || distSq >= nearestDistSq) continue;

                var rightDot = Vector2.Dot(toTarget / Mathf.Sqrt(distSq), shipRight);
                int side;
                Vector3 dir;
                if (rightDot >= cosThreshold)
                {
                    side = Starboard;
                    dir = GamePlane.PlaneDirToWorld(shipRight).normalized;
                }
                else if (rightDot <= -cosThreshold)
                {
                    side = Port;
                    dir = GamePlane.PlaneDirToWorld(-shipRight).normalized;
                }
                else
                {
                    continue;
                }

                nearest = other;
                nearestDistSq = distSq;
                nearestSide = side;
                nearestDir = dir;
            }

            if (!nearest) return;
            flank = nearestSide;
            lockedWorldDir = nearestDir;
            phase = Phase.Telegraphing;
            timer = telegraphSeconds;
        }

        private void BeginVolley()
        {
            phase = Phase.Firing;
            nextMuzzle = 0;
            FireNext();
        }

        private void FireNext()
        {
            var muzzles = Muzzles(flank);
            FireOne(muzzles[nextMuzzle]);
            nextMuzzle++;
            if (nextMuzzle >= muzzles.Length)
                EnterCooldown();
            else
                timer = rippleInterval;
        }

        private void FireOne(Transform muzzle)
        {
            var origin = GamePlane.WorldPointOnPlane(muzzle.position);
            var rotation = GamePlane.PlanePose(GamePlane.Normal, lockedWorldDir);
            var proj = SimplePool<Laser>.Get(projectilePrefab, origin, rotation);
            proj.Initialize(ship);
            proj.SetDamageScale(ship.ShotDamageScale);
            projectiles.Register(proj, proj.ReturnToPoolImmediate);
            proj.Launch(lockedWorldDir, origin + lockedWorldDir * telegraphLength);
        }

        private void EnterCooldown()
        {
            ClearLane();
            phase = Phase.Cooldown;
            timer = cooldownSeconds;
        }

        private void ClearLane()
        {
            flank = 0;
            nextMuzzle = 0;
            lockedWorldDir = Vector3.zero;
        }

        private Transform[] Muzzles(int side) => side == Port ? portMuzzles : starboardMuzzles;

        private void ValidateSettings()
        {
            if (triggerRange >= 1f && flankHalfAngleDegrees >= 5f && flankHalfAngleDegrees <= 80f
                && telegraphSeconds >= 0.05f && rippleInterval >= 0.01f
                && cooldownSeconds >= 0.1f && telegraphLength >= 1f)
                return;

            throw new InvalidOperationException(
                $"{nameof(BroadsideBattery)} on '{name}' has a timing, range, or arc outside its allowed range.");
        }

        private void RequireMuzzles(Transform[] muzzles, string side)
        {
            if (muzzles == null || muzzles.Length == 0)
                throw new InvalidOperationException($"{nameof(BroadsideBattery)} on '{name}' has no {side} muzzles.");
            for (var i = 0; i < muzzles.Length; i++)
            {
                if (!muzzles[i])
                    throw new InvalidOperationException(
                        $"{nameof(BroadsideBattery)} on '{name}' is missing {side} muzzle {i}.");
            }
        }
    }
}
