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

            var first = Launch(Muzzles[0], targetPoint, projectiles, damageMultiplier: damageMultiplier);
            for (var i = 1; i < Muzzles.Count; i++)
                Launch(Muzzles[i], targetPoint, projectiles, damageMultiplier: damageMultiplier);
            InvokeOnFire();

            return first;
        }

        protected virtual float DamageMultiplierBeforeFire => 1f;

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
            var proj = SimplePool<T>.Get(prefab, GamePlane.WorldPointOnPlane(muzzle.position), turn * muzzle.rotation);
            proj.Initialize(shooter);
            var grenade = projectilePrefab as Grenade;
            var missile = projectilePrefab as Missile;
            var authoredDamage = grenade
                ? grenade.WavePrefab.MaxDamage
                : missile
                    ? missile.Damage + missile.SplashDamage
                    : projectilePrefab.Damage;
            var baseScale = BaseShotDamageFactor * damageMultiplier;
            var totalScale = ClaimShotDamageFactor(authoredDamage * damageMultiplier, out var shotWord) * damageMultiplier;
            proj.SetDamageScale(baseScale, totalScale - baseScale);
            if (shotWord is { } word) proj.PopOnHit(word);
            projectiles.Register(proj, proj.ReturnToPoolImmediate);
            direction = GamePlane.WorldDirOnPlane(turn * muzzle.up);
            return proj;
        }

        /// <summary>Readies each projectile with this weapon's held behaviours before it flies.</summary>
        protected virtual void Prime(TProj projectile) { }
    }
}
