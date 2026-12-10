using System;
using Balance;
using Combat.Projectiles;
using UnityEngine;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate.Services.Projectiles;

namespace Combat.Weapons.Arsenal
{
    /// <summary>Ballistic autocannon: magazine-fed (<see cref="Rounds"/>), no heat, laser-class straight-line slugs.</summary>
    public class Rippers : WeaponBase<Laser>
    {
        [Tooltip("Full width in degrees of the planar cone each slug may deviate within.")]
        [Stat, SerializeField, Range(0f, 45f)] private float spreadDegrees;

        [Header("AI Firing")]
        [Tooltip("Max distance at which an AI gunner will open fire.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 18f;
        [Tooltip("Max aim error (degrees) at which an AI gunner will open fire.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 6f;

        [Header("Suppression")]
        [SerializeField] private WeaponBehaviourMod suppression;
        [Tooltip("With Suppression held: this many hits on one ship inside the window suppress it.")]
        [Stat, SerializeField, Min(1)] private int suppressionHits = 5;
        [Tooltip("With Suppression held: seconds the last hits must all land within.")]
        [Stat, SerializeField, Min(0f)] private float suppressionWindow = 0.5f;
        [Tooltip("With Suppression held: seconds each steady hit keeps the target slowed and off its keystone.")]
        [Stat, SerializeField, Min(0.01f)] private float suppressionHold = 0.4f;

        [Header("Rivet Drift")]
        [Tooltip("Behaviour key that twists an enemy hull struck off-centre.")]
        [SerializeField] private WeaponBehaviourMod rivetDrift;
        [Tooltip("Yaw impulse per metre of flank lever arm (N·s); increase for a stronger twist on off-centre hits.")]
        [SerializeField, Min(0f)] private float rivetYawImpulse = 1600f;

        public event Action<Vector3, Vector3> RivetTwisted;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        private SuppressingFire suppressing;
        private System.Random spreadRandom = new(0);

        public override FirePattern FirePattern => FirePattern.Alternating;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        public Rounds Rounds => rounds;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float Damage => projectilePrefab.Damage;
        public float SpreadDegrees => spreadDegrees;
        public float? ShotsPerSecond =>
            cooldown && cooldown.SecondsBetweenShots > 0f ? 1f / cooldown.SecondsBetweenShots : (float?)null;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
            suppressing = new SuppressingFire(suppressionHits, suppressionWindow, suppressionHold);
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;

            var yaw = ((float)spreadRandom.NextDouble() - 0.5f) * spreadDegrees;
            var slug = Launch(Muzzles[0], targetPoint, projectiles, yaw);
            InvokeOnFire();
            return slug;
        }

        public override void Reset()
        {
            base.Reset();
            spreadRandom = new System.Random(0);
        }

        protected override void Prime(Laser slug)
        {
            if (Behaviours.Holds(suppression)) slug.Suppress(suppressing);
            if (rivetDrift && Behaviours.Holds(rivetDrift))
                slug.Rivet(rivetYawImpulse, (point, flight) => RivetTwisted?.Invoke(point, flight));
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) =>
            Rounds && Rounds.CanFire() && InEnvelope(in context);

        internal float BaseDamage => Damage * BaseShotDamageFactor;
        internal float FireAngleTolerance => fireAngleTolerance;
        internal Cooldown CooldownCondition => cooldown;
    }
}
