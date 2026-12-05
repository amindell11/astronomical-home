using Balance;
using Combat.Projectiles;
using UnityEngine;
using Combat.Weapons.Conditions;
using Substrate.Services.Projectiles;

namespace Combat.Weapons.Arsenal
{
    /// <summary>Heavy slug gun: one slow shot that shoves its target, and kicks the shooter back.</summary>
    public class Cannons : WeaponBase<Laser>
    {
        [Header("AI Firing")]
        [Tooltip("Max distance at which an AI gunner will open fire.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 40f;
        [Tooltip("Max aim error (degrees) at which an AI gunner will open fire.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 4f;

        [Header("Recoil")]
        [Tooltip("Impulse (N·s) that pushes the shooter back along the barrel on each shot. 0 disables the kick; raising it shoves the hull harder, roughly recoil / hull mass in m/s per shot.")]
        [Stat, SerializeField, Min(0f)] private float recoil = 1500f;

        [Header("Conditions")]
        [Tooltip("Cooldown condition that spaces shots; its seconds-between-shots sets the fire rate. Unwired, Awake takes the one on this object.")]
        [Stat, SerializeField] private Cooldown cooldown;

        public override FirePattern FirePattern => FirePattern.Single;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { cooldown };
        public float Damage => projectilePrefab.Damage;
        public float Recoil => recoil;

        protected override void Awake()
        {
            base.Awake();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            var first = base.Fire(targetPoint, projectiles);
            var body = shooter?.Body;
            if (!first || !body) return first;
            body.AddForceAtPosition(-FireDirection * recoil, FireOrigin, ForceMode.Impulse);
            return first;
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) =>
            CanFire() && InEnvelope(in context);

        internal float BaseDamage => Damage * BaseShotDamageFactor;
        internal float FireAngleTolerance => fireAngleTolerance;
        internal Cooldown CooldownCondition => cooldown;
    }
}
