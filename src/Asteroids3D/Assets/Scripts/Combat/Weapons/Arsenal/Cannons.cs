using System;
using Balance;
using Combat.Weapons.Mods;
using Substrate;
using Utils;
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

        [Header("Airburst Detonator")]
        [Tooltip("Behaviour key that allows a second trigger press to split a flying shell.")]
        [SerializeField] private WeaponBehaviourMod airburstDetonator;
        [Tooltip("Pooled hot shrapnel projectile used when the shell splits.")]
        [Stat, SerializeField] private Laser airburstShrapnel;
        [Tooltip("Number of fragments in the airburst fan; more fragments divide the shell's damage into smaller hits.")]
        [Stat, SerializeField, Min(1)] private int airburstShrapnelCount = 7;
        [Tooltip("Full forward cone width in degrees; increase for wider coverage.")]
        [Stat, SerializeField, Range(0f, 90f)] private float airburstConeDegrees = 40f;
        [Tooltip("Fraction of the original shell damage shared among the fragments; 1 preserves total damage.")]
        [Stat, SerializeField, Range(0f, 1f)] private float airburstDamageShare = 0.85f;
        [Tooltip("Fragment impact impulse multiplier; lower values keep shrapnel from shoving like full shells.")]
        [Stat, SerializeField, Range(0f, 1f)] private float airburstShoveScale = 0.25f;

        [Header("Siege Brace")]
        [Tooltip("Behaviour key that braces the cannon while the hull moves slowly.")]
        [SerializeField] private WeaponBehaviourMod siegeBrace;
        [Tooltip("Maximum planar hull speed in m/s at which the brace engages; raise to brace while drifting faster.")]
        [Stat, SerializeField, Min(0f)] private float siegeSpeedThreshold = 3f;
        [Tooltip("Launch speed multiplier for braced slugs; 1 leaves speed unchanged.")]
        [Stat, SerializeField, Min(1f)] private float siegeSpeedScale = 1.85f;
        [Tooltip("Target shove multiplier for braced slugs; 1 leaves impulse unchanged.")]
        [Stat, SerializeField, Min(1f)] private float siegeShoveScale = 1.6f;
        [Tooltip("Maximum breakable rock mass in kg that a braced slug pierces once; larger allows bigger rocks.")]
        [Stat, SerializeField, Min(0f)] private float maxPierceAsteroidMass = 250f;

        private Laser liveShell;
        private bool releasedSinceShot;
        public bool SiegeBraced => siegeBrace && Behaviours.Holds(siegeBrace) && shooter?.Body
            && GamePlane.WorldDirToPlane(shooter.Body.linearVelocity).sqrMagnitude <= siegeSpeedThreshold * siegeSpeedThreshold;

        [Header("Conditions")]
        [Tooltip("Cooldown condition that spaces shots; its seconds-between-shots sets the fire rate. Unwired, Awake takes the one on this object.")]
        [Stat, SerializeField] private Cooldown cooldown;

        public override FirePattern FirePattern => FirePattern.Single;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed * (SiegeBraced ? siegeSpeedScale : 1f);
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
            if (airburstShrapnel) SimplePool<Laser>.Warm(airburstShrapnel);
        }

        private void OnDestroy() => ClearLiveShell();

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

        public override void HandleTrigger(in WeaponCommand cmd, IProjectileService projectiles)
        {
            if (!airburstDetonator || !Behaviours.Holds(airburstDetonator))
            {
                base.HandleTrigger(in cmd, projectiles);
                return;
            }
            if (!cmd.held) releasedSinceShot = true;
            if (liveShell)
            {
                if (releasedSinceShot && cmd.pressed) Detonate(projectiles);
                return;
            }
            base.HandleTrigger(in cmd, projectiles);
        }

        protected override void Prime(Laser slug)
        {
            if (SiegeBraced)
            {
                slug.TuneFlight(siegeSpeedScale, 1f, siegeShoveScale, maxPierceAsteroidMass);
                slug.Paint(new Color(2f, 1.8f, 1.2f));
            }
            if (airburstDetonator && Behaviours.Holds(airburstDetonator)) slug.ArmAirburst();
        }

        private void Detonate(IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            var shell = liveShell;
            var position = shell.transform.position;
            var velocity = GamePlane.WorldDirOnPlane(shell.rb.linearVelocity);
            var forward = velocity.sqrMagnitude > 1e-6f ? velocity.normalized : GamePlane.WorldDirOnPlane(shell.transform.up).normalized;
            var damageEach = shell.Damage * shell.DamageScale * airburstDamageShare / airburstShrapnelCount;
            for (var i = 0; i < airburstShrapnelCount; i++)
            {
                var fraction = airburstShrapnelCount == 1 ? 0.5f : i / (float)(airburstShrapnelCount - 1);
                var direction = Quaternion.AngleAxis((fraction - 0.5f) * airburstConeDegrees, GamePlane.Normal) * forward;
                var fragment = SimplePool<Laser>.Get(airburstShrapnel, position, GamePlane.PlanePose(GamePlane.Normal, direction));
                fragment.Initialize(shell.Shooter);
                fragment.SetDamageScale(damageEach / fragment.Damage);
                fragment.TuneFlight(1f, 1f, airburstShoveScale, 0f);
                fragment.Paint(new Color(2f, 0.85f, 0.18f));
                projectiles.Register(fragment, fragment.ReturnToPoolImmediate);
                fragment.Launch(direction, position + direction);
            }
            shell.BurstAirburst();
            shell.ReturnToPoolImmediate();
        }

        private void ClearLiveShell()
        {
            if (liveShell)
            {
                liveShell.ReturnedToPool -= ClearLiveShell;
                liveShell.DisarmAirburst();
            }
            liveShell = null;
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            var braced = SiegeBraced;
            var airburst = airburstDetonator && Behaviours.Holds(airburstDetonator);
            if (airburst && liveShell) return null;
            var first = base.Fire(targetPoint, projectiles);
            if (first && airburst)
            {
                liveShell = (Laser)first;
                liveShell.ReturnedToPool += ClearLiveShell;
                releasedSinceShot = false;
            }
            if (first && braced)
            {
                thrustStallRemaining = assistPauseRemaining = recoilCapBoost = 0f;
                recoilCapSteps = 0;
                return first;
            }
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
            ClearLiveShell();
            releasedSinceShot = false;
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
