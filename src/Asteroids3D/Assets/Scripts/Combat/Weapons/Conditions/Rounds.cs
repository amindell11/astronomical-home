using Balance;
using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Mods;
using UnityEngine;

namespace Combat.Weapons.Conditions
{
    /// <summary>
    /// What an ammo display renders: the read-only, event-driven face of <see cref="Rounds"/>.
    /// (Co-located with its sole implementer; C# disallows implementing an interface nested
    /// in the implementing class itself.)
    /// </summary>
    public interface IAmmoReadout : IWeaponReadout
    {
        int AmmoCount { get; }
        int MaxAmmo { get; }
        Rounds.RefillMode Refill { get; }
        bool IsReloading { get; }
        float ReloadProgress { get; }
        float RoundProgress(int index);
        event Action<int> OnAmmoCountChanged;
        event Action OnReloadStarted;
        event Action OnReloadCompleted;
    }

    public class Rounds : WeaponCondition, IAmmoReadout, IRecoveryReadout
    {
        public enum RefillMode { Magazine = 0, PerRound = 1, Sequential = 2 }

        [Header("Ammo System")]
        [Stat, SerializeField] private int maxAmmo = 4;

        [Tooltip("Seconds until spent rounds come back (see Refill). 0 = never; ammo only refills on Reset (ship respawn).")]
        [Stat, SerializeField, Min(0f)] private float reloadTime = 0f;

        [Tooltip("Magazine: the whole magazine refills Reload Time after it empties. " +
                 "PerRound: each round comes back Reload Time after it was fired. " +
                 "Sequential: one round returns each Reload Time, preserving progress when firing.")]
        [Stat, SerializeField] private RefillMode refill = RefillMode.Magazine;

        public event Action<int> OnAmmoCountChanged;
        public event Action OnReloadStarted;
        public event Action OnReloadCompleted;

        /// <summary>Raised once per tick in which the reload clock brings rounds back.</summary>
        public event Action Recovered;

        public int AmmoCount { get; private set; }
        public bool RecoveryBoosted => weapon.RecoveryScale > 1f;
        public int MaxAmmo => mods.Rounds(maxAmmo);
        public float ReloadTime => mods.Apply(WeaponModField.ReloadSpeed, reloadTime);
        public RefillMode Refill => refill;
        public bool IsReloading { get; private set; }

        public float ReloadProgress =>
            !IsReloading ? 0f
            : refill == RefillMode.PerRound ? Mathf.Clamp01(1f - (roundDueTimes.Peek() - regenClock) / ReloadTime)
            : Mathf.Clamp01(reloadElapsed / ReloadTime);

        internal float NextRoundRemaining
        {
            get
            {
                if (!IsReloading || ReloadTime <= 0f) return 0f;
                var scale = Mathf.Max(weapon ? weapon.RecoveryScale : 1f, 0.01f);
                var raw = refill == RefillMode.PerRound
                    ? Mathf.Max(0f, roundDueTimes.Peek() - regenClock)
                    : Mathf.Max(0f, ReloadTime - reloadElapsed);
                return raw / scale;
            }
        }

        public float RoundProgress(int index)
        {
            if (index < AmmoCount) return 1f;
            if (!IsReloading) return 0f;
            if (refill == RefillMode.Sequential) return index == AmmoCount ? ReloadProgress : 0f;
            return refill == RefillMode.Magazine
                ? ReloadProgress
                : Mathf.Clamp01(1f - (roundDueTimes.ElementAt(index - AmmoCount) - regenClock) / ReloadTime);
        }

        private float reloadElapsed;
        private int knownMax;

        // FIFO works because every round shares one duration: the front always lands first.
        private readonly Queue<float> roundDueTimes = new();
        private float regenClock;

        private void Awake()
        {
            Reset();
        }

        private void FixedUpdate() => Tick(Time.fixedDeltaTime * weapon.RecoveryScale);

        /// <summary>
        /// Advances the reload timer by <paramref name="dt"/> seconds. Production drives this each
        /// fixed step with <c>Time.fixedDeltaTime</c> times the weapon's recovery scale (via <see cref="FixedUpdate"/>); tests can drive it directly
        /// for deterministic, zero-wall-time coverage.
        /// </summary>
        public void Tick(float dt)
        {
            if (!IsReloading) return;

            if (refill == RefillMode.PerRound)
                TickPerRound(dt);
            else if (refill == RefillMode.Sequential)
                TickSequential(dt);
            else
                TickMagazine(dt);
        }

        private void TickSequential(float dt)
        {
            reloadElapsed += dt;
            var restored = 0;
            while (AmmoCount < MaxAmmo && reloadElapsed >= ReloadTime - HalfStep)
            {
                reloadElapsed -= ReloadTime;
                AmmoCount++;
                restored++;
            }
            if (restored == 0) return;

            if (AmmoCount == MaxAmmo)
            {
                reloadElapsed = 0f;
                IsReloading = false;
                OnReloadCompleted?.Invoke();
            }
            OnAmmoCountChanged?.Invoke(AmmoCount);
            Recovered?.Invoke();
        }

        private void TickMagazine(float dt)
        {
            reloadElapsed += dt;
            if (reloadElapsed < ReloadTime - HalfStep) return;

            IsReloading = false;
            AmmoCount = MaxAmmo;
            OnReloadCompleted?.Invoke();
            OnAmmoCountChanged?.Invoke(AmmoCount);
            Recovered?.Invoke();
        }

        private void TickPerRound(float dt)
        {
            regenClock += dt;
            var restored = 0;
            while (roundDueTimes.Count > 0 && roundDueTimes.Peek() <= regenClock + HalfStep)
            {
                roundDueTimes.Dequeue();
                restored++;
            }
            if (restored == 0) return;

            AmmoCount += restored;
            if (roundDueTimes.Count == 0)
            {
                IsReloading = false;
                regenClock = 0f;
                OnReloadCompleted?.Invoke();
            }
            OnAmmoCountChanged?.Invoke(AmmoCount);
            Recovered?.Invoke();
        }

        public override void Reset()
        {
            IsReloading = false;
            reloadElapsed = 0f;
            roundDueTimes.Clear();
            regenClock = 0f;
            AmmoCount = MaxAmmo;
            knownMax = AmmoCount;
            OnAmmoCountChanged?.Invoke(AmmoCount);
        }

        // Rounds a pick adds arrive loaded, so the counter shows the pick at once.
        protected override void OnModsChanged()
        {
            var added = MaxAmmo - knownMax;
            knownMax = MaxAmmo;
            if (added <= 0) return;
            AmmoCount += added;
            OnAmmoCountChanged?.Invoke(AmmoCount);
        }

        public override bool CanFire()
        {
            return AmmoCount > 0;
        }

        public override void ProcessFire()
        {
            AmmoCount--;
            OnAmmoCountChanged?.Invoke(AmmoCount);
            if (ReloadTime <= 0f) return;

            if (refill == RefillMode.PerRound)
            {
                roundDueTimes.Enqueue(regenClock + ReloadTime);
                if (!IsReloading) StartReload();
            }
            else if (refill == RefillMode.Sequential)
            {
                if (!IsReloading) StartReload();
            }
            else if (AmmoCount <= 0)
            {
                reloadElapsed = 0f;
                StartReload();
            }
        }

        /// <summary>Dumps the rounds left and reloads the magazine; per-round refill has no magazine to reload.</summary>
        public void Reload()
        {
            if (refill != RefillMode.Magazine || ReloadTime <= 0f || IsReloading || AmmoCount >= MaxAmmo) return;
            AmmoCount = 0;
            OnAmmoCountChanged?.Invoke(AmmoCount);
            reloadElapsed = 0f;
            StartReload();
        }

        private void StartReload()
        {
            IsReloading = true;
            OnReloadStarted?.Invoke();
        }

        /// <summary>
        /// Configures the magazine at runtime (weapon tuning / upgrades) and resets it to full.
        /// Serialized fields act as the authored inspector defaults.
        /// </summary>
        public void Configure(int maxAmmo, float reloadTime, RefillMode refill = RefillMode.Magazine)
        {
            this.maxAmmo = maxAmmo;
            this.reloadTime = reloadTime;
            this.refill = refill;
            Reset();
        }
    }
}
