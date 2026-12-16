using Balance;
using System;
using Combat.Projectiles;
using Substrate;
using UnityEngine;
using Utils;
using Substrate.Services.Projectiles;

namespace Combat.Weapons
{
    public abstract class WeaponBase<TProj> : WeaponComponent where TProj : ProjectileBase
    {
        [Header("Launcher Settings")]
        [Stat, SerializeField] internal TProj projectilePrefab;

        protected override void Awake()
        {
            base.Awake();
            SimplePool<TProj>.Warm(projectilePrefab);
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            // An untracked projectile could outlive its context; a deliberate null is refused before conditions consume charge/ammo.
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            var damageMultiplier = DamageMultiplierBeforeFire;
            if (!TrySpendFireConditions()) return null;

            var first = Shoot(targetPoint, projectiles, damageMultiplier);
            InvokeOnFire();
            return first;
        }

        /// <summary>Launches one paid-for shot and returns its first projectile; by default, one per muzzle.</summary>
        protected virtual ProjectileBase Shoot(Vector3 targetPoint, IProjectileService projectiles, float damageMultiplier)
        {
            var first = Launch(Muzzles[0], targetPoint, projectiles, damageMultiplier: damageMultiplier);
            for (var i = 1; i < Muzzles.Count; i++)
                Launch(Muzzles[i], targetPoint, projectiles, damageMultiplier: damageMultiplier);
            return first;
        }

        protected virtual float DamageMultiplierBeforeFire => 1f;

        /// <summary>Max aim error in degrees inside the default envelope.</summary>
        internal virtual float FireAngleTolerance => 0f;

        public override bool InEnvelope(in TargetingContext context) => context.Within(FireRange, FireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) => CanFire() && InEnvelope(in context);

        protected TProj Launch(Transform muzzle, Vector3 targetPoint, IProjectileService projectiles,
            float yawDegrees = 0f, float damageMultiplier = 1f)
        {
            var proj = Ready(projectilePrefab, muzzle, targetPoint, projectiles, yawDegrees, damageMultiplier, out var direction);
            Prime(proj);
            proj.Launch(direction, targetPoint);
            return proj;
        }

        /// <summary>Checks out, scales and registers a shot of any projectile type; the caller primes and launches it along <paramref name="direction"/>.</summary>
        protected T Ready<T>(T prefab, Transform muzzle, Vector3 targetPoint, IProjectileService projectiles,
            float yawDegrees, float damageMultiplier, out Vector3 direction) where T : ProjectileBase
        {
            var turn = Quaternion.AngleAxis(yawDegrees + PlayerAimTrimYaw(targetPoint), GamePlane.Normal);
            var proj = ReadyFrom(prefab, muzzle.position, turn * muzzle.rotation, projectiles, damageMultiplier);
            direction = GamePlane.WorldDirOnPlane(turn * muzzle.up);
            return proj;
        }

        /// <summary>Launches one projectile from <paramref name="position"/> along <paramref name="rotation"/>'s up axis, claiming its shot damage like a muzzle shot.</summary>
        protected TProj LaunchFrom(Vector3 position, Quaternion rotation, Vector3 targetPoint, IProjectileService projectiles,
            float damageMultiplier = 1f)
        {
            var proj = ReadyFrom(projectilePrefab, position, rotation, projectiles, damageMultiplier);
            Prime(proj);
            proj.Launch(GamePlane.WorldDirOnPlane(rotation * Vector3.up), targetPoint);
            return proj;
        }

        private T ReadyFrom<T>(T prefab, Vector3 position, Quaternion rotation, IProjectileService projectiles,
            float damageMultiplier) where T : ProjectileBase
        {
            var proj = SimplePool<T>.Get(prefab, GamePlane.WorldPointOnPlane(position), rotation);
            proj.Initialize(shooter);
            var grenade = prefab as Grenade;
            var missile = prefab as Missile;
            var authoredDamage = grenade
                ? grenade.WavePrefab.MaxDamage
                : missile
                    ? missile.Damage + missile.SplashDamage
                    : prefab.Damage;
            var baseScale = BaseShotDamageFactor * damageMultiplier;
            var totalScale = ClaimShotDamageFactor(authoredDamage * damageMultiplier, out var shotWord) * damageMultiplier;
            proj.SetDamageScale(baseScale, totalScale - baseScale);
            if (shotWord is { } word) proj.PopOnHit(word);
            projectiles.Register(proj, proj.ReturnToPoolImmediate);
            return proj;
        }

        /// <summary>Readies each projectile with this weapon's held behaviours before it flies.</summary>
        protected virtual void Prime(TProj projectile) { }
    }
}
