using System;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal readonly struct HoldShot
    {
        public HoldShot(float time, int side)
        {
            Time = time;
            Side = side;
        }

        public float Time { get; }
        public int Side { get; }
    }

    internal sealed class HoldSchedule
    {
        internal readonly List<HoldShot> shots = new();
        internal readonly List<float> heat = new();
        internal readonly List<float> spin = new();
        internal readonly List<int> ammo = new();

        public IReadOnlyList<HoldShot> Shots => shots;
        public IReadOnlyList<float> Heat => heat;
        public IReadOnlyList<float> Spin => spin;
        public IReadOnlyList<int> Ammo => ammo;
        public float LockT { get; internal set; }
        public float EndT { get; internal set; }
        public float SimLength { get; internal set; }
        public float Dead0 { get; internal set; }
    }

    /// <summary>
    /// A held trigger stepped on a weapon prefab's authored conditions, without spawning it,
    /// through lockout and recovery. The picture reads this schedule instead of fixed times.
    /// </summary>
    internal static class HoldReplay
    {
        internal const float Step = .02f;
        private const int Steps = 6000;

        public static HoldSchedule Run(WeaponComponent weapon, RangeLook look)
        {
            if (!weapon) throw new ArgumentNullException(nameof(weapon));
            if (!look) throw new ArgumentNullException(nameof(look));

            Cooldown cooldown;
            var hasHeat = false;
            var maxHeat = 0f;
            var heatPerShot = 0f;
            var cooling = 0f;
            var coolDelay = 0f;
            var penalty = 0f;
            var hasRounds = false;
            var maxAmmo = 0;
            var reloadTime = 0f;
            var lasers = weapon as Lasers;
            var rippers = weapon as Rippers;
            var scatterguns = weapon as Scatterguns;
            if (lasers)
            {
                cooldown = lasers.CooldownCondition;
                var gauge = lasers.Heat;
                if (!cooldown || !gauge)
                    throw new InvalidOperationException($"{weapon.name} needs its cooldown and heat.");
                hasHeat = true;
                maxHeat = gauge.MaxHeat;
                heatPerShot = gauge.HeatPerShot;
                cooling = gauge.EffectiveCoolingRate;
                coolDelay = gauge.CoolDownDelay;
                penalty = gauge.OverheatPenaltyTime;
            }
            else if (rippers)
            {
                cooldown = rippers.CooldownCondition;
                var rounds = rippers.Rounds;
                if (!cooldown || !rounds)
                    throw new InvalidOperationException($"{weapon.name} needs its cooldown and rounds.");
                hasRounds = true;
                maxAmmo = rounds.MaxAmmo;
                reloadTime = rounds.ReloadTime;
            }
            else if (scatterguns)
            {
                cooldown = scatterguns.CooldownCondition;
                var rounds = scatterguns.Rounds;
                if (!cooldown || !rounds)
                    throw new InvalidOperationException($"{weapon.name} needs its cooldown and rounds.");
                hasRounds = true;
                maxAmmo = rounds.MaxAmmo;
                reloadTime = rounds.ReloadTime;
            }
            else
                throw new InvalidOperationException($"{weapon.name} is not a bolt weapon.");

            var projectile = ((WeaponBase<Laser>)weapon).projectilePrefab;
            if (!projectile)
                throw new InvalidOperationException($"{weapon.name} has no projectile prefab.");
            var speed = projectile.LaserSpeed;
            if (speed <= 0f)
                throw new InvalidOperationException($"{weapon.name} has no projectile speed.");

            var fireRate = cooldown.FireRate;
            var spinUp = cooldown.SpinUpTime;
            var coldRate = cooldown.ColdFireRate;
            var spinDown = cooldown.SpinDownTime;
            var schedule = Replay(weapon.name, hasHeat, maxHeat, heatPerShot, cooling, coolDelay, penalty,
                hasRounds, maxAmmo, reloadTime, fireRate, spinUp, coldRate, spinDown);
            if (schedule.shots.Count == 0)
                throw new InvalidOperationException($"{weapon.name} did not finish a held-trigger replay.");

            var mark = scatterguns
                ? look.ScattergunBoltLength
                : look.BoltLength(weapon.FirePattern);
            var flight = (projectile.MaxDistance + mark) / speed;
            var last = schedule.shots[schedule.shots.Count - 1].Time;
            schedule.SimLength = schedule.EndT;
            schedule.Dead0 = Mathf.Min(schedule.SimLength, Mathf.Max(schedule.LockT, last + flight) + .25f);
            return schedule;
        }

        internal static float At(IReadOnlyList<float> samples, float time)
        {
            var index = Mathf.FloorToInt(time / Step + 1e-6f);
            if (index < 0) index = 0;
            if (index >= samples.Count) index = samples.Count - 1;
            return samples[index];
        }

        internal static int At(IReadOnlyList<int> samples, float time)
        {
            var index = Mathf.FloorToInt(time / Step + 1e-6f);
            if (index < 0) index = 0;
            if (index >= samples.Count) index = samples.Count - 1;
            return samples[index];
        }

        private static HoldSchedule Replay(string weaponName, bool hasHeat, float maxHeat, float heatPerShot,
            float cooling, float coolDelay, float penalty, bool hasRounds, int maxAmmo, float reloadTime,
            float fireRate, float spinUp, float coldRate, float spinDown)
        {
            var clock = 0f;
            var next = 0f;
            var fired = false;
            var spin = spinUp > 0f ? 0f : 1f;
            var side = 0;
            var heat = 0f;
            var last = -100f;
            var over = false;
            var ammo = hasRounds ? maxAmmo : 0;
            var reloading = false;
            var reloadFor = 0f;
            var locked = false;
            var ended = false;
            var schedule = new HoldSchedule();
            for (var i = 0; i < Steps && !ended; i++)
            {
                if (!locked && clock >= next - Step * .5f)
                {
                    var gap = spinUp > 0f ? Mathf.Lerp(coldRate, fireRate, spin) : fireRate;
                    next = (!fired || clock > next + Step ? clock : next) + gap;
                    fired = true;
                    schedule.shots.Add(new HoldShot(clock, side));
                    side ^= 1;
                    if (hasHeat)
                    {
                        heat = Mathf.Min(heat + heatPerShot, maxHeat);
                        last = clock;
                        if (heat >= maxHeat)
                        {
                            over = true;
                            locked = true;
                            schedule.LockT = clock;
                        }
                    }

                    if (hasRounds)
                    {
                        ammo -= 1;
                        if (ammo <= 0)
                        {
                            reloading = true;
                            reloadFor = 0f;
                            locked = true;
                            schedule.LockT = clock;
                        }
                    }
                }

                schedule.heat.Add(heat);
                schedule.spin.Add(spin);
                schedule.ammo.Add(ammo);
                clock += Step;
                if (spinUp > 0f)
                {
                    var firing = fired && clock <= next + Step;
                    if (firing)
                        spin = Mathf.Min(1f, spin + Step / spinUp);
                    else if (spinDown > 0f)
                        spin = Mathf.Max(0f, spin - Step / spinDown);
                    else
                        spin = 0f;
                }

                if (hasHeat && heat > 0f && clock >= last + (over ? penalty : coolDelay) + Step * .5f)
                {
                    heat -= cooling * Step;
                    if (heat <= cooling * Step * .5f) heat = 0f;
                    if (over && heat <= 0f)
                    {
                        over = false;
                        schedule.EndT = clock;
                        ended = true;
                    }
                }

                if (hasRounds && reloading)
                {
                    reloadFor += Step;
                    if (reloadFor >= reloadTime - Step * .5f)
                    {
                        reloading = false;
                        ammo = maxAmmo;
                        schedule.EndT = Mathf.Max(clock, next);
                        ended = true;
                    }
                }
            }

            if (!ended)
                throw new InvalidOperationException($"{weaponName} did not finish a held-trigger replay.");
            return schedule;
        }
    }
}
