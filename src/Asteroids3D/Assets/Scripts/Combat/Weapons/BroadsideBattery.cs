using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Ships;
using Ships.Registry;
using Substrate;
using Substrate.Services.Projectiles;
using UnityEngine;
using Utils;

namespace Combat.Weapons
{
    /// <summary>
    /// Hull-mounted port and starboard flank cannon battery for the Bulwark elite.
    /// It finds a live enemy in either flank arc, locks a firing lane through a cancellable
    /// wind-up, then ripples slugs through <see cref="IProjectileService"/>.
    /// A stall or jam during the wind-up or the ripple cancels the lane and spends the full cooldown.
    /// Arc: https://github.com/amindell11/astronomical-home/issues/1765
    /// </summary>
    public sealed class BroadsideBattery : MonoBehaviour
    {
        private enum Phase { Idle, Telegraphing, Firing, Cooldown }

        private const int Port = -1;
        private const int Starboard = 1;

        [Tooltip("Slug prefab fired from each muzzle. It must be a Laser so the shared laser pool can spawn it. The Bastion broadside slug is a Pellet, which is a Laser. Leave empty only until the hull is wired.")]
        [SerializeField] private Laser projectilePrefab;

        [Tooltip("Port muzzles, fired from the first entry to the last during a port volley. The Bulwark elite has four. A missing entry is invalid and the battery refuses to arm.")]
        [SerializeField] private Transform[] portMuzzles;

        [Tooltip("Starboard muzzles, fired from the first entry to the last during a starboard volley. The Bulwark elite has four. A missing entry is invalid and the battery refuses to arm.")]
        [SerializeField] private Transform[] starboardMuzzles;

        [Tooltip("Metres from this hull's centre to an enemy that can start a volley. Enemies farther out are ignored. Raising it opens the flank on more distant targets. Lowering it waits until they are closer. The floor is 1.")]
        [SerializeField, Min(1f)] private float triggerRange = 22f;

        [Tooltip("Half-width, in degrees, of each flank cone. Port is centred on the hull's negative right, starboard on its positive right. 35 is a 70-degree cone. Raising it toward 80 lets targets nearer the nose or tail start a volley. Lowering it toward 5 demands they sit almost dead abeam.")]
        [SerializeField, Range(5f, 80f)] private float flankHalfAngleDegrees = 35f;

        [Tooltip("Seconds the locked lane is shown before the first slug. Raising it lengthens the warning. Lowering it makes the volley start sooner. The floor is 0.05. A stall during this wind-up cancels the volley.")]
        [SerializeField, Min(0.05f)] private float telegraphSeconds = 0.7f;

        [Tooltip("Seconds between slugs after the first, which fires as the wind-up ends. Raising it stretches the ripple. Lowering it bunches the slugs. The floor is 0.01.")]
        [SerializeField, Min(0.01f)] private float rippleInterval = 0.09f;

        [Tooltip("Seconds after a volley, or after a stall cancels one, before another lane can lock. Raising it spaces volleys out. Lowering it lets the flank fire more often. The floor is 0.1. A cancel spends this full time.")]
        [SerializeField, Min(0.1f)] private float cooldownSeconds = 5.5f;

        [Tooltip("Length, in metres, of the locked lane from each muzzle along the flank. Slugs are aimed at the far end of this lane. Raising it lengthens the tell and the aim point. Lowering it shortens both. The floor is 1.")]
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

        public event Action<int> VolleyStarted;
        public event Action TelegraphCancelled;
        public event Action<Laser> SlugFired;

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

        internal void SetRegistry(IShipRegistry shipRegistry)
        {
            if (shipRegistry == null)
            {
                registry = null;
                return;
            }

            if (shipRegistry is not ShipRegistry ships)
                throw new InvalidOperationException(
                    $"{nameof(BroadsideBattery)} on '{name}' scans {nameof(ShipRegistry.ActiveShips)}, " +
                    $"and {shipRegistry.GetType().Name} does not expose them.");
            registry = ships;
        }

        internal void ResetBattery()
        {
            var cancel = phase is Phase.Telegraphing or Phase.Firing;
            ClearLane();
            phase = Phase.Idle;
            timer = 0f;
            if (cancel) TelegraphCancelled?.Invoke();
        }

        private void FixedUpdate()
        {
            if (!initialized || !ship || !ship.gameObject.activeInHierarchy)
            {
                if (phase != Phase.Idle) ResetBattery();
                return;
            }

            if ((phase is Phase.Telegraphing or Phase.Firing) && !ship.Status.CanFire)
            {
                CancelToCooldown();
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
                if (other.teamNumber == ship.teamNumber || other.Lock.IsConcealed) continue;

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
            VolleyStarted?.Invoke(flank);
        }

        private void BeginVolley()
        {
            var muzzles = Muzzles(flank);
            if (muzzles.Length == 0)
            {
                EnterCooldown();
                return;
            }

            if (muzzles.Length == 1)
            {
                FireOne(muzzles[0]);
                EnterCooldown();
                return;
            }

            phase = Phase.Firing;
            nextMuzzle = 0;
            FireOne(muzzles[0]);
            nextMuzzle = 1;
            timer = rippleInterval;
        }

        private void FireNext()
        {
            var muzzles = Muzzles(flank);
            if (nextMuzzle >= muzzles.Length)
            {
                EnterCooldown();
                return;
            }

            FireOne(muzzles[nextMuzzle]);
            nextMuzzle++;
            if (nextMuzzle >= muzzles.Length)
                EnterCooldown();
            else
                timer = rippleInterval;
        }

        private void FireOne(Transform muzzle)
        {
            if (!muzzle)
                throw new InvalidOperationException(
                    $"{nameof(BroadsideBattery)} on '{name}' is missing a muzzle on the locked flank.");

            var origin = GamePlane.WorldPointOnPlane(muzzle.position);
            var rotation = GamePlane.PlanePose(GamePlane.Normal, lockedWorldDir);
            var proj = SimplePool<Laser>.Get(projectilePrefab, origin, rotation);
            proj.Initialize(ship);
            proj.SetDamageScale(ship.ShotDamageScale);
            projectiles.Register(proj, proj.ReturnToPoolImmediate);
            proj.Launch(lockedWorldDir, origin + lockedWorldDir * telegraphLength);
            SlugFired?.Invoke(proj);
        }

        private void CancelToCooldown()
        {
            ClearLane();
            phase = Phase.Cooldown;
            timer = cooldownSeconds;
            TelegraphCancelled?.Invoke();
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

        private Transform[] Muzzles(int side) => side switch
        {
            Port => portMuzzles,
            Starboard => starboardMuzzles,
            _ => Array.Empty<Transform>(),
        };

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
