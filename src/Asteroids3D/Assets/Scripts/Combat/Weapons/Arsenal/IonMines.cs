using System;
using AI.Navigation.MPC;
using Balance;
using Combat.Projectiles;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate;
using Substrate.Services.Projectiles;
using Unity.Mathematics;
using UnityEngine;

namespace Combat.Weapons.Arsenal
{
    /// <summary>
    /// Drops one ion mine at a time, with the Virus and Static field mods.
    /// An AI drops it only with its target inside the lay range; its pilot picks the moment.
    /// </summary>
    public class IonMines : WeaponBase<IonMine>
    {
        [Header("Virus")]
        [SerializeField] private WeaponBehaviourMod virus;

        [Header("Static field")]
        [SerializeField] private WeaponBehaviourMod staticField;

        [Header("AI")]
        [Tooltip("An AI carrier drops a mine only with its target this close.")]
        [Stat, SerializeField, Min(0f)] private float layRange = 25f;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        private IonMine live;

        public override bool AutoFire => false;
        public override bool IsOrdnance => true;
        public Rounds Rounds => rounds;
        public bool Live => live;
        public float LayRange => layRange;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float BlastRadius => projectilePrefab.BlastPrefab.MaxRadius;
        public float StallSeconds => projectilePrefab.BlastPrefab.StallSeconds;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        // The mine deals no damage, so damage mods never land on it.
        public override bool Supports(WeaponModField field) =>
            field != WeaponModField.Damage && base.Supports(field);

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            var mine = (IonMine)base.Fire(targetPoint, projectiles);
            if (!mine) return null;
            mine.Carry(Behaviours.Holds(virus), Behaviours.Holds(staticField));
            live = mine;
            mine.ReturnedToPool += OnMineEnded;
            return mine;
        }

        public override bool CanFire() => !live && base.CanFire();

        public override bool InEnvelope(in TargetingContext context) =>
            context.distanceToTarget <= layRange;

        public override bool HoldTrigger(TargetingContext context) =>
            CanFire() && InEnvelope(in context);

        public override ActuatorSpec DescribeActuator(ActuatorRole role)
        {
            var maxAmmo = rounds ? Mathf.Max(1, rounds.MaxAmmo) : 1;
            var ammo = rounds ? rounds.AmmoCount : 1;
            var isMag = rounds && rounds.Refill == Rounds.RefillMode.Magazine;
            var reloadTime = rounds ? rounds.ReloadTime / Mathf.Max(RecoveryScale, 0.1f) : 0f;
            var reloadLeft = rounds && ammo <= 0 && rounds.IsReloading ? reloadTime * (1f - rounds.ReloadProgress) : 0f;
            var cdLeft = Mathf.Max(reloadLeft, cooldown ? cooldown.CooldownRemaining : 0f);
            var cadence = cooldown ? Mathf.Max(cooldown.SecondsBetweenShots, 1f) : 3f;
            return new ActuatorSpec
            {
                role = role,
                resourceKind = isMag ? ResourceKind.Magazine : ResourceKind.PerRound,
                active = 1,
                canTriggerNow = CanFire() ? (byte)1 : (byte)0,
                needsLos = 0,
                breaksConcealment = 1,
                dropsHazard = 1,
                maxRange = layRange,
                halfConeRad = Mathf.PI,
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
                hazardRadius = BlastRadius,
                hazardTriggerRadius = projectilePrefab ? projectilePrefab.ProximityRadius : BlastRadius,
                hazardArmTime = projectilePrefab ? projectilePrefab.ArmingTime : 0.5f,
                hazardDropGap = projectilePrefab ? projectilePrefab.DropGap : 1.5f,
                hazardValue = 40f + StallSeconds * 15f,
            };
        }

        public override int LiveHazards(Span<TacticalHazard> hazards)
        {
            if (!live || hazards.Length == 0) return 0;
            var p = GamePlane.WorldPointToPlane(live.transform.position);
            hazards[0] = new TacticalHazard
            {
                position = new float2(p.x, p.y),
                radius = BlastRadius,
                triggerRadius = live.ProximityRadius,
                armingRemaining = Mathf.Max(0f, live.ArmingTime - live.SinceLaunch),
                value = 40f + StallSeconds * 15f,
            };
            return 1;
        }

        public override void Reset()
        {
            base.Reset();
            OnMineEnded();
        }

        private void OnMineEnded()
        {
            if (live)
                live.ReturnedToPool -= OnMineEnded;
            live = null;
        }
    }
}
