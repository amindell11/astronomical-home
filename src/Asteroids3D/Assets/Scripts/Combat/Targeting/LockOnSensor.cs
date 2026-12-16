using Balance;
using System;
using AI.Scanning.Sensors;
using Combat.Weapons.Arsenal;
using Movement;
using Ships;
using UnityEngine;
using Utils;
using Ships.Registry;
using Substrate;

namespace Combat.Targeting
{
    public class LockOnSensor : MonoBehaviour, ILockStateSource
    {
        private const float ScanInterval = 0.1f;
        private const float FanRayStepDeg = 5f;
        private const float FanSphereRadius = 2f;

        [Header("Lock-On Settings")]
        [Tooltip("Full width (degrees) of the cone around the ship's nose, measured from its centre, in which a target can be acquired and held.")]
        [Stat, SerializeField] internal float lockOnConeAngle = 30f;
        [Tooltip("Seconds a target must stay in the cone before the lock is acquired.")]
        [Stat, SerializeField] private float lockOnTime = 0.6f;
        [Tooltip("Seconds an acquired lock is held before it drops and must be re-acquired.")]
        [Stat, SerializeField] private float lockExpiry = 3f;
        [Tooltip("Seconds after acquisition a lock holds outside the cone, range or sightline; stealth still breaks it. Player sensors only.")]
        [Stat, SerializeField, Min(0f)] private float lockGrace = 1f;
        [Tooltip("Seconds before this launcher can start another lock when its target breaks acquisition at 75% or later. Zero allows an immediate retry. Higher values give the target longer to attack.")]
        [Stat, SerializeField, Min(0f)] private float lateBreakRecovery;

        [SerializeField] internal Missiles weapon;

        internal float MaxLockDistance => weapon.projectilePrefab.Reach;

        private readonly Collider[] fanHits = new Collider[64];
        internal TargetLock targetLock;
        private int shipMask;
        private IShipRegistry registry;
        private ShipId selfShipId;
        internal Ship selfShip;
        private Coroutine scanRoutine;
        private WaitForSeconds scanWait;

        public event Action<LockState, LockState> OnStateChanged;

        public LockState State => targetLock?.State ?? LockState.Idle;
        public ITargetable CurrentTarget => targetLock?.CurrentTarget;
        public float LockProgress => targetLock?.LockProgress ?? 0f;
        public float LockedFor => targetLock?.LockedFor ?? 0f;
        internal float LockOnTime => lockOnTime;
        public float GraceLeft => State == LockState.Locked && selfShip && selfShip.Flight && selfShip.Flight.IsPlayer
            ? Mathf.Max(0f, lockGrace - targetLock.LockedFor)
            : 0f;
        public bool HasRegistry => registry != null;

        internal Kinematics Pose => selfShip.Kinematics;

        public void SetRegistry(IShipRegistry shipRegistry)
        {
            if (ReferenceEquals(registry, shipRegistry))
                return;

            if (shipRegistry != null && !selfShip)
                throw new InvalidOperationException(
                    $"{nameof(LockOnSensor)} '{name}' has no {nameof(Ship)} above it: the sensor measures from its ship's centre, " +
                    "so only a ship-mounted sensor can take a registry.");

            registry = shipRegistry;

            if (registry == null)
            {
                StopScanRoutine();
                enabled = false;
                return;
            }

            if (!gameObject.activeInHierarchy)
                return;

            if (!enabled)
                enabled = true;
            else
                StartScanRoutineIfNeeded();
        }

        private void Awake()
        {
            if (!weapon)
                weapon = GetComponent<Missiles>();

            selfShip = GetComponentInParent<Ship>();
            if (selfShip)
                selfShipId = new ShipId(selfShip.GetInstanceID());

            targetLock = new TargetLock(lockOnTime, lockExpiry, CanLock, lateBreakRecovery);
            targetLock.OnStateChanged += HandleTargetLockStateChanged;

            shipMask = LayerIds.Mask(LayerIds.Ship);
        }

        private void Start()
        {
            scanWait = new WaitForSeconds(ScanInterval);
            if (registry == null)
                enabled = false;
        }

        private bool CanLock()
        {
            // A wired missile ignores the lock, so the sensor never starts one.
            return weapon && weapon.CanFire() && !weapon.WireGuided && selfShip.Status.CanLock;
        }

        private void OnEnable()
        {
            StartScanRoutineIfNeeded();
        }

        private void OnDisable()
        {
            // Death and park deactivate the ship. The HUD loop stops only when this reports Idle.
            targetLock?.Cancel();
            StopScanRoutine();
        }

        private void OnDestroy()
        {
            targetLock?.Cancel();
            StopScanRoutine();
            if (targetLock == null) return;
            // The target's channel outlives this sensor; cancelling drops the lock's subscription to it.
            targetLock.Cancel();
            targetLock.OnStateChanged -= HandleTargetLockStateChanged;
        }

        private void FixedUpdate()
        {
            if (registry == null)
                return;
            if (!selfShip.Status.CanLock && State is LockState.Locking or LockState.Locked)
                targetLock.Cancel();
            targetLock.Update(Time.deltaTime, IsAcquired(CurrentTarget) || GraceLeft > 0f && IsValid(CurrentTarget));
        }

        private System.Collections.IEnumerator ScanRoutine()
        {
            while (enabled && registry != null)
            {
                if (targetLock.CanStartNewLock())
                    ScanForTarget();
                yield return scanWait;
            }

            scanRoutine = null;
        }

        private void StartScanRoutineIfNeeded()
        {
            if (scanRoutine != null || registry == null || targetLock == null || !enabled)
                return;
            scanRoutine = StartCoroutine(ScanRoutine());
        }

        private void StopScanRoutine()
        {
            if (scanRoutine == null)
                return;

            StopCoroutine(scanRoutine);
            scanRoutine = null;
        }

        public ITargetable ConsumeLock() => targetLock.ConsumeLock();

        /// <summary>Drops any lock in progress or held and restarts the scan cadence (respawn reset); an inactive ship restarts via OnEnable instead.</summary>
        public void ResetLock()
        {
            targetLock?.Cancel();
            StopScanRoutine();
            if (gameObject.activeInHierarchy)
                StartScanRoutineIfNeeded();
        }

        private void ScanForTarget()
        {
            var bestTarget = FindBestTargetInCone();
            if (bestTarget != null)
                targetLock.TryStartLock(bestTarget);
        }

        private bool IsAcquired(ITargetable t)
        {
            if (!IsValid(t)) return false;
            var pose = Pose;
            var target = PlanePoint(t);
            return InRange(pose, target) && InCone(pose, target) && InLineOfSight(pose, t);
        }

        // A dead ship is switched off, and can wait a while to be destroyed.
        private static bool IsValid(ITargetable t) => Exists(t) && t.TargetPoint.gameObject.activeInHierarchy;

        // Destroyed MonoBehaviours pass the interface null-check, so test the underlying Object.
        private static bool Exists(ITargetable t) =>
            (t is UnityEngine.Object obj ? obj : t != null) && t.TargetPoint;

        private static Vector2 PlanePoint(ITargetable t) => GamePlane.WorldPointToPlane(t.TargetPoint.position);

        private bool InRange(in Kinematics pose, Vector2 target) =>
            TargetingMath.DistanceTo(pose, target) <= MaxLockDistance;

        private bool InCone(in Kinematics pose, Vector2 target) =>
            TargetingMath.AngleTo(pose, target) <= lockOnConeAngle / 2f;

        private static bool InLineOfSight(in Kinematics pose, ITargetable t) =>
            LineOfSight.IsClear(GamePlane.PlanePointToWorld(pose.pos), t.TargetPoint.position, t.TargetPoint);

        private ITargetable FindBestTargetInCone()
        {
            if (registry == null)
                return null;

            var pose = Pose;
            var origin = GamePlane.PlanePointToWorld(pose.pos);
            var colliderCount = RayFanSensor.Detect(
                origin,
                GamePlane.PlaneDirToWorld(pose.Forward),
                MaxLockDistance,
                lockOnConeAngle,
                FanRayStepDeg,
                FanSphereRadius,
                shipMask,
                fanHits);

            ITargetable bestCandidate = null;
            var smallestAngle = lockOnConeAngle / 2f;

            for (var i = 0; i < colliderCount; i++)
            {
                if (!registry.TryGetShip(fanHits[i], out var ship, selfShipId)) continue;
                if (!registry.IsHostile(selfShipId, ship.Id)) continue;
                if (!IsValid(ship) || ship.Lock.IsConcealed || !ship.Lock.LockCanStartFrom(origin)) continue;

                var angle = TargetingMath.AngleTo(pose, PlanePoint(ship));

                if (angle >= smallestAngle) continue;

                smallestAngle = angle;
                bestCandidate = ship;
            }

            return bestCandidate;
        }

        private void HandleTargetLockStateChanged(LockState previous, LockState next)
        {
            OnStateChanged?.Invoke(previous, next);
        }
    }
}
