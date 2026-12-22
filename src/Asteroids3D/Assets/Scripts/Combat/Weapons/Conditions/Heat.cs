using Balance;
using System;
using Combat.Weapons.Mods;
using UnityEngine;

namespace Combat.Weapons.Conditions
{
    public interface IHeatReadout : IWeaponReadout
    {
        float HeatPct { get; }
        bool Overheated { get; }
        event Action OnOverheat;
    }

    public class Heat : WeaponCondition, IHeatReadout, IRecoveryReadout
    {
        [Header("Heat System")]
        [Stat, SerializeField] private float maxHeat = 100f;
        [Stat, SerializeField] private float heatPerShot = 25f;
        [Tooltip("Fraction of heat per shot at zero spin, rising linearly to full heat per shot at full spin.")]
        [Stat, SerializeField, Range(0f, 1f)] private float coldHeatScale = 1f;
        [Tooltip("Heat units shed per second while cooling.")]
        [Stat, SerializeField] private float coolingRate = 50f;
        [Tooltip("Seconds before cooling starts after a normal shot.")]
        [Stat, SerializeField] private float coolDownDelay = 0.5f;
        [Tooltip("Seconds before cooling starts after overheating.")]
        [Stat, SerializeField] private float overheatPenaltyTime = 1.5f;

        private Cooldown cooldown;
        private float clock;
        private float lastShotTime = -100f;

        public event Action OnOverheat;

        /// <summary>Raised when an overheat lockout ends.</summary>
        public event Action Recovered;

        public float CurrentHeat { get; private set; }
        public bool RecoveryBoosted => weapon.RecoveryScale > 1f;
        public float MaxHeat => mods.Apply(WeaponModField.HeatCapacity, maxHeat);
        public float HeatPerShot => heatPerShot;
        public float HeatPct => MaxHeat > 0f ? CurrentHeat / MaxHeat : 0f;
        public bool Overheated { get; private set; }
        internal int OverheatCount { get; private set; }

        private float CoolingRate => mods.Apply(WeaponModField.Cooling, coolingRate);
        internal float EffectiveCoolingRate => CoolingRate * (weapon ? weapon.RecoveryScale : 1f);
        internal float CoolDownDelay => coolDownDelay;
        internal float OverheatPenaltyTime => overheatPenaltyTime;
        internal float CoolDelayRemaining
        {
            get
            {
                if (CurrentHeat <= 0f) return 0f;
                var delay = Overheated ? overheatPenaltyTime : coolDownDelay;
                var rem = Mathf.Max(0f, lastShotTime + delay - clock);
                return rem / Mathf.Max(weapon ? weapon.RecoveryScale : 1f, 0.01f);
            }
        }

        internal float HeatAtSpin(float spin) => heatPerShot * Mathf.Lerp(coldHeatScale, 1f, spin);

        private float ShotHeat => HeatAtSpin(cooldown ? cooldown.Spin : 1f);

        private void Awake() => cooldown = GetComponent<Cooldown>();

        private void FixedUpdate() => Tick(Time.fixedDeltaTime * weapon.RecoveryScale);

        public void Tick(float dt)
        {
            clock += dt;

            if (CurrentHeat <= 0)
            {
                Overheated = false;
                return;
            }

            var delay = Overheated ? overheatPenaltyTime : coolDownDelay;
            if (clock < lastShotTime + delay + HalfStep) return;

            CurrentHeat -= CoolingRate * dt;
            if (CurrentHeat <= CoolingRate * HalfStep) CurrentHeat = 0f;

            // Full lockout by design: partial cooling never re-enables fire.
            if (!Overheated || CurrentHeat > 0f) return;
            Overheated = false;
            Recovered?.Invoke();
        }

        public override bool CanFire()
        {
            return !Overheated;
        }

        private bool WouldBeOverheated(float heat) => heat >= MaxHeat;

        public bool WouldOverheatOnNextShot() => WouldBeOverheated(CurrentHeat + ShotHeat);

        /// <summary>Null when cooling between shots keeps pace, so continuous fire never overheats.</summary>
        public int? ShotsToOverheat(float secondsBetweenShots)
        {
            if (heatPerShot >= MaxHeat) return 1;
            var netHeatPerShot = heatPerShot - CoolingRate * Mathf.Max(0f, secondsBetweenShots - coolDownDelay);
            if (netHeatPerShot <= 0f) return null;
            return 1 + Mathf.CeilToInt((MaxHeat - heatPerShot) / netHeatPerShot);
        }

        public override void ProcessFire()
        {
            CurrentHeat = Mathf.Min(CurrentHeat + ShotHeat, MaxHeat);
            lastShotTime = clock;

            if (!WouldBeOverheated(CurrentHeat) || Overheated) return;
            Overheated = true;
            OverheatCount++;
            OnOverheat?.Invoke();
        }

        public override void Reset()
        {
            CurrentHeat = 0f;
            clock = 0f;
            lastShotTime = -100f;
            Overheated = false;
        }

        public void Configure(float maxHeat, float heatPerShot, float coolingRate,
                              float coolDownDelay, float overheatPenaltyTime)
        {
            this.maxHeat = maxHeat;
            this.heatPerShot = heatPerShot;
            this.coolingRate = coolingRate;
            this.coolDownDelay = coolDownDelay;
            this.overheatPenaltyTime = overheatPenaltyTime;
            Reset();
        }
    }
}
