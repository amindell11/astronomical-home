using System;
using AI.Navigation.MPC;
using Balance;
using Combat.Projectiles;
using UnityEngine;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate.Services.Projectiles;

namespace Combat.Weapons.Arsenal
{
    /// <summary>Short-range spread gun: one trigger pull fans its pellets across a cone and spends one shell.</summary>
    public class Scatterguns : WeaponBase<Laser>
    {
        [Header("Spread")]
        [Tooltip("Pellets per trigger pull.")]
        [Stat, SerializeField, Min(1)] private int pellets = 8;
        [Tooltip("Full width of the fan.")]
        [Stat, SerializeField, Range(0f, 90f)] private float spreadDegrees = 20f;

        [Header("AI Firing")]
        [Tooltip("Max distance at which an AI gunner will open fire.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 12f;
        [Tooltip("Max aim error (degrees) at which an AI gunner will open fire.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 10f;
        [Tooltip("Distance an AI pilot carrying this weapon holds from its target.")]
        [Stat, SerializeField, Min(0f)] private float holdRange = 8f;

        [Header("Stopping Power")]
        [SerializeField] private WeaponBehaviourMod stoppingPower;
        [Tooltip("With Stopping power held: extra impulse (N·s) per pellet, times how many of the pull's pellets have landed on that body so far.")]
        [Stat, SerializeField, Min(0f)] private float stoppingShove = 150f;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        public override FirePattern FirePattern => FirePattern.Single;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        public override float? HoldRange => holdRange;
        public Rounds Rounds => rounds;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float Damage => projectilePrefab.Damage;
        public float Range => projectilePrefab.MaxDistance;
        public int Pellets => pellets;
        public float SpreadDegrees => spreadDegrees;

        /// <summary>With Stopping power held, per pellet landing: the point, and how many of the pull's pellets that body has taken.</summary>
        public event Action<Vector3, int> PelletLanded;
        public float? ShotsPerSecond =>
            cooldown && cooldown.SecondsBetweenShots > 0f ? 1f / cooldown.SecondsBetweenShots : (float?)null;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;

            var muzzle = Muzzles[0];
            var blast = Behaviours.Holds(stoppingPower) ? new PelletBlast(stoppingShove) : null;
            if (blast != null) blast.Landed += (point, count) => PelletLanded?.Invoke(point, count);
            Laser first = null;
            var half = spreadDegrees * 0.5f;
            var last = pellets - 1;
            for (var i = 0; i < pellets; i++)
            {
                var yaw = last <= 0 ? 0f : Mathf.Lerp(-half, half, i / (float)last);
                var pellet = Launch(muzzle, targetPoint, projectiles, yaw);
                if (blast != null) ((Pellet)pellet).JoinBlast(blast);
                if (!first) first = pellet;
            }

            InvokeOnFire();
            return first;
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) =>
            Rounds && Rounds.CanFire() && InEnvelope(in context);

        public override ActuatorSpec DescribeActuator(ActuatorRole role)
        {
            var maxAmmo = rounds ? Mathf.Max(1, rounds.MaxAmmo) : 1;
            var ammo = rounds ? rounds.AmmoCount : 1;
            var isMag = !rounds || rounds.Refill == Rounds.RefillMode.Magazine;
            var reloadTime = rounds ? rounds.ReloadTime / Mathf.Max(RecoveryScale, 0.1f) : 0f;
            var reloadLeft = rounds && ammo <= 0 && rounds.IsReloading ? reloadTime * (1f - rounds.ReloadProgress) : 0f;
            var cdLeft = Mathf.Max(reloadLeft, cooldown ? cooldown.CooldownRemaining : 0f);
            var cadence = cooldown ? Mathf.Max(cooldown.SecondsBetweenShots, 0.1f) : 0.45f;
            return new ActuatorSpec
            {
                role = role,
                resourceKind = isMag ? ResourceKind.Magazine : ResourceKind.PerRound,
                active = 1,
                canTriggerNow = CanFire() ? (byte)1 : (byte)0,
                needsLos = 1,
                breaksConcealment = 1,
                damage = Damage * ShotDamageFactor * pellets,
                projectileSpeed = ProjectileSpeed,
                spreadRad = spreadDegrees * Mathf.Deg2Rad,
                maxRange = fireDistance,
                halfConeRad = fireAngleTolerance * Mathf.Deg2Rad,
                chargeThrustScale = 1f,
                activeThrustScale = 1f,
                activeSpeedScale = 1f,
                activeManeuverabilityScale = 1f,
                activeShotDamageScale = 1f,
                exposureScale = 1f,
                resourceStress = ammo <= 0 ? 1f : 1f - ammo / (float)maxAmmo,
                stressPerUse = 1f / maxAmmo,
                recoveryPerSec = !isMag && reloadTime > 0f ? (1f / maxAmmo) / reloadTime : 0f,
                reloadTime = reloadTime,
                ammoCount = ammo,
                maxAmmo = maxAmmo,
                cooldownRemaining = cdLeft,
                cadenceSeconds = cadence,
            };
        }
    }
}
