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
        [Tooltip("Seconds after each shot that thrust and strafe stay stalled while turning and the keystone still respond. 0 disables the stall. Raising it makes the ship drift longer before the engines catch; a typical value is a fraction of a second.")]
        [Stat, SerializeField, Min(0f)] private float thrustStall = 0.12f;
        [Tooltip("Seconds after each shot that flight assist does not counter-brake drift on released movement axes. 0 lets assist brake immediately. Raising it lengthens the unassisted coast; a typical value is a fraction of a second.")]
        [Stat, SerializeField, Min(0f)] private float assistPause = 0.35f;

        [Header("Conditions")]
        [Tooltip("Cooldown condition that spaces shots; its seconds-between-shots sets the fire rate. Unwired, Awake takes the one on this object.")]
        [Stat, SerializeField] private Cooldown cooldown;

        public override FirePattern FirePattern => FirePattern.Single;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { cooldown };
        public float Damage => projectilePrefab.Damage;
        public float Recoil => recoil;
        public float ThrustStall => thrustStall;
        public float AssistPause => assistPause;

        public override bool StallsThrusters => thrustStallRemaining > 0f;
        public override bool PausesFlightAssist => assistPauseRemaining > 0f;
        public override float SpeedCapBoost => recoilCapSteps > 0 ? recoilCapBoost : 0f;

        private float thrustStallRemaining;
        private float assistPauseRemaining;
        private float recoilCapBoost;
        private int recoilCapSteps;

        protected override void Awake()
        {
            base.Awake();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        private void FixedUpdate()
        {
            if (thrustStallRemaining > 0f)
                thrustStallRemaining = Mathf.Max(0f, thrustStallRemaining - Time.fixedDeltaTime);
            if (assistPauseRemaining > 0f)
                assistPauseRemaining = Mathf.Max(0f, assistPauseRemaining - Time.fixedDeltaTime);
            if (recoilCapSteps <= 0) return;
            recoilCapSteps--;
            if (recoilCapSteps == 0)
                recoilCapBoost = 0f;
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            var first = base.Fire(targetPoint, projectiles);
            var body = shooter?.Body;
            if (!first || !body) return first;
            if (recoil > 0f)
            {
                body.AddForceAtPosition(-FireDirection * recoil, FireOrigin, ForceMode.Impulse);
                thrustStallRemaining = thrustStall;
                assistPauseRemaining = assistPause;
                recoilCapBoost = body.mass > 0f ? recoil / body.mass : 0f;
                // Two steps guarantee order-50 movement reads the boost before drag bleed starts.
                recoilCapSteps = recoilCapBoost > 0f ? 2 : 0;
            }
            return first;
        }

        public override void Reset()
        {
            base.Reset();
            thrustStallRemaining = 0f;
            assistPauseRemaining = 0f;
            recoilCapBoost = 0f;
            recoilCapSteps = 0;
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
