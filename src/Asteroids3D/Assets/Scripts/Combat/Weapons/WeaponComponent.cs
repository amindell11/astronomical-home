using System;
using System.Collections.Generic;
using System.Linq;
using AI.Gunnery;
using AI.Scanning;
using Combat.Projectiles;
using Combat.Targeting;
using Movement;
using UnityEngine;
using Substrate;
using Substrate.Services.Projectiles;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Loot;
using Ships;

namespace Combat.Weapons
{
    /// <summary>Target geometry fed to <see cref="WeaponComponent.InEnvelope"/>/<see cref="WeaponComponent.HoldTrigger"/>.</summary>
    public struct TargetingContext
    {
        public float distanceToTarget;
        public float angleToTarget;
        public bool hasLineOfSight;

        public bool Within(float maxDistance, float maxAngle) =>
            hasLineOfSight && distanceToTarget <= maxDistance && angleToTarget <= maxAngle;
    }

    /// <summary>Which hull sockets a weapon's shots leave from: the centre, one side per shot, or both sides at once.</summary>
    public enum FirePattern
    {
        Single,
        Alternating,
        Volley,
    }

    public abstract class WeaponComponent : MonoBehaviour
    {
        public Transform firePoint;
        private Transform otherSide;
        // A volley's muzzles flank its fire point, which stays centred for its sound and gunsight.
        private Transform[] muzzles;

        public Vector3 FireOrigin => GamePlane.WorldPointOnPlane((firePoint ? firePoint : transform).position);
        public Vector3 FireDirection => GamePlane.WorldDirOnPlane((firePoint ? firePoint : transform).up);

        protected float PlayerAimTrimYaw(Vector3 targetPoint) =>
            !IsOrdnance && shooter is { UsesAimTrim: true }
                ? AimTrim.TrimYawDegrees(FireDirection, FireOrigin, targetPoint, shooter.AimTrimShipRadius)
                : 0f;

        [Tooltip("Name shown on this weapon's HUD readout panel. Empty = the prefab name.")]
        [SerializeField] private string displayName;
        [Tooltip("One or two short lines shown on the hangar's weapon screen.")]
        [SerializeField, TextArea(2, 3)] private string hangarDescription;
        [Tooltip("One short line on the hangar weapon panel, behind a red caution mark. The single fact most likely to change a pick, for example \"Engines cut while it charges.\" Keep it to one line at console size.")]
        [SerializeField, TextArea(1, 1)] private string hangarCatch;
        [Tooltip("One or two keywords shown as tags under the hangar description.")]
        [SerializeField] private string[] hangarTags;
        [SerializeField] private Sprite hudIcon;

        [Header("AI")]
        [Tooltip("Optional aim settings that override the pilot's when this weapon owns the aim slot. Leave empty to use the pilot's settings.")]
        [SerializeField] private AimSettings aimSettingsOverride;

        public AimSettings AimSettingsOverride => aimSettingsOverride;
        public Sprite HudIcon => hudIcon;
        public string HangarDescription => hangarDescription;
        public string HangarCatch => hangarCatch;
        public IReadOnlyList<string> HangarTags => hangarTags ?? Array.Empty<string>();
        protected IShooter shooter;
        protected WeaponCondition[] conditions;
        private List<IWeaponReadout> readouts;

        public bool LockedOut => OverheatCycle.HasValue;
        internal int? OverheatCycle
        {
            get
            {
                var heat = Condition<Heat>();
                return heat && heat.Overheated ? heat.OverheatCount : null;
            }
        }
        
        public event Action OnFire;

        /// <summary>The mods in force on this mount; the authored weapon until a controller hands some down.</summary>
        public WeaponMods Mods { get; private set; } = WeaponMods.None;

        /// <summary>The held weapon behaviour mods that land on this mount.</summary>
        public HeldBehaviours Behaviours { get; } = new();

        /// <summary>Multiplier on a shot's authored damage from weapon mods alone, before keystone multipliers.</summary>
        internal float BaseShotDamageFactor => Mods.Factor(WeaponModField.Damage);

        protected float ClaimShotDamageFactor(float damage, out Ships.Presentation.Word? word)
        {
            word = shooter?.ShotWord;
            var scale = shooter?.ClaimShotDamageScale(damage * BaseShotDamageFactor) ?? 1f;
            if (scale <= 1f) word = null;
            return BaseShotDamageFactor * scale;
        }

        /// <summary>Whether this weapon may hurt the ship: not its own, nor one on its team.</summary>
        protected bool IsFoe(Ship ship)
        {
            var own = shooter as Ship;
            return ship && !(own && own.teamNumber == ship.teamNumber);
        }

        /// <summary>Multiplier on how fast this weapon's conditions reload and cool, from its shooter.</summary>
        public float RecoveryScale => shooter?.RecoveryScale ?? 1f;

        protected virtual void Awake()
        {
            shooter = GetComponentInParent<IShooter>();
            conditions = GetComponents<WeaponCondition>();
            if (!firePoint) firePoint = transform;
            muzzles ??= new[] { firePoint };
            foreach (var condition in conditions)
            {
                condition.Initialize(this);
                condition.SetMods(Mods);
            }
        }

        public virtual FirePattern FirePattern => FirePattern.Single;

        /// <summary>An ordnance fills a ship's ordnance slot; every other weapon fills its weapon slot.</summary>
        public virtual bool IsOrdnance => false;

        public void Initialize(Transform centre, Transform left, Transform right)
        {
            var alternating = FirePattern == FirePattern.Alternating;
            firePoint = alternating ? left : centre;
            otherSide = alternating ? right : null;
            muzzles = FirePattern == FirePattern.Volley ? new[] { left, right } : new[] { firePoint };
        }

        protected IReadOnlyList<Transform> Muzzles => muzzles;

        /// <summary>Puts <paramref name="mods"/> in force on this mount and its conditions; pre-Awake they are handed down in Awake.</summary>
        public void SetMods(WeaponMods mods)
        {
            Mods = mods ?? throw new ArgumentNullException(nameof(mods));
            if (conditions == null) return;
            foreach (var condition in conditions)
                condition.SetMods(mods);
        }

        // Serialized refs, not Awake's lookup, so a prefab asset judges fit like its mount.
        protected virtual WeaponCondition[] AuthoredConditions => Array.Empty<WeaponCondition>();

        /// <summary>Whether this weapon has the field a mod changes, prefab asset or live mount alike.</summary>
        public virtual bool Supports(WeaponModField field) => field switch
        {
            WeaponModField.FireRate => Has<Cooldown>(),
            WeaponModField.Damage => true,
            WeaponModField.HeatCapacity or WeaponModField.Cooling => Has<Heat>(),
            WeaponModField.Magazine => Has<Rounds>(),
            WeaponModField.ReloadSpeed => Reloads(),
            WeaponModField.ChargeSpeed => Has<ChargeTime>(),
            _ => false,
        };

        private bool Reloads()
        {
            var rounds = Condition<Rounds>();
            return rounds && rounds.ReloadTime > 0f;
        }

        private bool Has<T>() where T : WeaponCondition => Condition<T>();

        private T Condition<T>() where T : WeaponCondition
        {
            foreach (var condition in AuthoredConditions)
            {
                var match = condition as T;
                if (match) return match;
            }
            return null;
        }

        /// <summary>Fires one shot at <paramref name="targetPoint"/>, registering every projectile and returning the first; never store the registry.</summary>
        public abstract ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles);

        /// <summary>Muzzle speed of this weapon's projectile, used for AI intercept lead. 0 if not applicable.</summary>
        public virtual float ProjectileSpeed => 0f;

        /// <summary>Max distance at which an AI gunner engages with this weapon, for diagnostics/telemetry. 0 if not distance-gated.</summary>
        public virtual float FireRange => 0f;

        /// <summary>Where an AI gunner aims this weapon at a target: by default the intercept lead for <see cref="ProjectileSpeed"/>.</summary>
        public virtual Vector2 AimPoint(in Kinematics shooterPose, Vector2 targetPos, Vector2 targetVel) =>
            TargetingMath.AimPoint(in shooterPose, targetPos, targetVel, ProjectileSpeed);

        /// <summary>The distance an AI pilot carrying this weapon holds from its target; null leaves the pilot's own.</summary>
        public virtual float? HoldRange => null;

        /// <summary>Writes the circles an AI pilot carrying this weapon keeps out of right now; returns how many. None by default.</summary>
        public virtual int KeepOutCircles(Span<DetectedObstacle.PlaneCircle> circles) => 0;

        /// <summary>Aim error (degrees) out to which the gunsight raycasts line of sight; past it the target reads as unseen.</summary>
        internal virtual float LineOfSightAngle => LosCache.DefaultRayAngle;

        /// <summary>True when this weapon drops behind the hull rather than firing forward along the aim ray.</summary>
        internal virtual bool DropsBehindShip => false;

        /// <summary>The charge-up gauge of a hold-to-charge weapon; null for a weapon that fires without one.</summary>
        public virtual ChargeTime Charge => null;

        /// <summary>True while this weapon holds its ship's engines off: no thrust, strafe or keystone, only turning.</summary>
        public virtual bool CutsEngines => false;

        /// <summary>True while this weapon stalls thrust and strafe, keeping turning and keystone.</summary>
        public virtual bool StallsThrusters => false;

        /// <summary>Extra linear speed headroom in m/s demanded by recoil on the current step.</summary>
        public virtual float SpeedCapBoost => 0f;

        /// <summary>Full-auto repeats while held; semi-auto fires once per press. Only this weapon's <see cref="HandleTrigger"/> interprets it.</summary>
        public virtual bool AutoFire => true;

        /// <summary>Applies one step of trigger state; the weapon owns its firing semantics (charge weapons override to fire on release/full charge).</summary>
        public virtual void HandleTrigger(in WeaponCommand cmd, IProjectileService projectiles)
        {
            if (AutoFire ? cmd.held : cmd.pressed)
                Fire(cmd.targetPoint, projectiles);
        }

        /// <summary>Drops a held shot unfired, for a trigger cut off rather than released.</summary>
        public virtual void DropHold()
        {
            if (Charge) Charge.Reset();
        }

        public void Reload()
        {
            foreach (var condition in conditions)
            {
                var rounds = condition as Rounds;
                if (rounds) rounds.Reload();
            }
        }

        public virtual bool CanFire()
        {
            for (var i = 0; i < conditions.Length; i++)
                if (!conditions[i].CanFire()) return false;
            return true;
        }

        protected bool TrySpendFireConditions()
        {
            if (!CanFire()) return false;
            foreach (var condition in conditions)
                condition.ProcessFire();
            return true;
        }

        /// <summary>Name shown on this weapon's HUD readout panel.</summary>
        public string DisplayName => string.IsNullOrEmpty(displayName)
            ? name.Replace("(Clone)", string.Empty).Trim()
            : displayName;

        /// <summary>Displayable state (readout conditions, lock source, the weapon's own readout), built lazily post-Awake; pre-Awake returns empty WITHOUT caching.</summary>
        public IReadOnlyList<IWeaponReadout> Readouts
        {
            get
            {
                if (readouts != null) return readouts;
                if (conditions == null) return Array.Empty<IWeaponReadout>();

                readouts = new List<IWeaponReadout>(conditions.OfType<IWeaponReadout>());
                if (LockSource != null)
                    readouts.Add(LockSource);
                var self = this as IWeaponReadout;
                if (self != null)
                    readouts.Add(self);
                return readouts;
            }
        }

        /// <summary>The lock-state source driving this weapon's guidance UI, or null if it has none.</summary>
        public virtual ILockStateSource LockSource => null;

        /// <summary>Geometric firing envelope only (distance/angle/LOS) — readiness (heat/charge/lock/ammo) excluded.</summary>
        public virtual bool InEnvelope(in TargetingContext context) => false;

        /// <summary>The weapon's fire plan, called once per engaged step; its state clears in <see cref="Reset"/>.</summary>
        public virtual bool HoldTrigger(TargetingContext context)
        {
            return false;
        }

        /// <summary>The ship's keystone just put it down at <paramref name="arrivalPosition"/>; a combo behaviour may fire from there.</summary>
        public virtual void OnKeystoneArrived(Vector3 arrivalPosition, IProjectileService projectiles) { }

        public virtual void Reset()
        {
            // Null before Awake (a mount instantiated under an inactive ship): nothing live to reset.
            if (conditions == null) return;
            foreach (var condition in conditions)
                condition.Reset();
        }
        // ReSharper disable Unity.PerformanceAnalysis
        protected void InvokeOnFire()
        {
            OnFire?.Invoke();
            // After the handlers, so the fire sound plays at the side that fired.
            if (!otherSide) return;
            (firePoint, otherSide) = (otherSide, firePoint);
            muzzles[0] = firePoint;
        }
    }
}
