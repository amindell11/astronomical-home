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
        public List<HoldShot> Shots { get; } = new();
        public List<float> Heat { get; } = new();
        public List<int> Ammo { get; } = new();
        public float LockT { get; set; }
        public float EndT { get; set; }
        public float Dead0 { get; set; }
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
            var lasers = weapon as Lasers;
            var rippers = weapon as Rippers;
            var scatterguns = weapon as Scatterguns;
            var cooldown = lasers ? lasers.CooldownCondition
                : rippers ? rippers.CooldownCondition
                : scatterguns.CooldownCondition;
            var gauge = lasers ? lasers.Heat : null;
            var rounds = rippers ? rippers.Rounds : scatterguns ? scatterguns.Rounds : null;
            var projectile = ((WeaponBase<Laser>)weapon).projectilePrefab;
            if (!cooldown || !(gauge || rounds) || !projectile || projectile.LaserSpeed <= 0f)
                throw new InvalidOperationException(
                    $"{weapon.name} needs its cooldown, its heat or rounds, and a moving projectile.");

            var schedule = new HoldSchedule();
            if (!Replay(schedule, cooldown, gauge, rounds))
                throw new InvalidOperationException($"{weapon.name} did not finish a held-trigger replay.");

            var mark = scatterguns ? look.ScattergunBoltLength : look.BoltLength(weapon.FirePattern);
            var flight = (projectile.MaxDistance + mark) / projectile.LaserSpeed;
            var last = schedule.Shots[schedule.Shots.Count - 1].Time;
            schedule.Dead0 = Mathf.Min(schedule.EndT, Mathf.Max(schedule.LockT, last + flight) + .25f);
            return schedule;
        }

        internal static T At<T>(List<T> samples, float time) =>
            samples[Mathf.Clamp(Mathf.FloorToInt(time / Step + 1e-6f), 0, samples.Count - 1)];

        // False when the weapon never locks out and recovers.
        private static bool Replay(HoldSchedule schedule, Cooldown cooldown, Heat gauge, Rounds rounds)
        {
            var spinUp = cooldown.SpinUpTime;
            var spin = spinUp > 0f ? 0f : 1f;
            var cooling = gauge ? gauge.EffectiveCoolingRate * Step : 0f;
            var ammo = rounds ? rounds.MaxAmmo : 0;
            var clock = 0f;
            var next = 0f;
            var last = 0f;
            var heat = 0f;
            var reloadFor = 0f;
            var locked = false;
            for (var i = 0; i < Steps; i++)
            {
                if (!locked && clock >= next - Step * .5f)
                {
                    var gap = spinUp > 0f
                        ? Mathf.Lerp(cooldown.ColdFireRate, cooldown.FireRate, spin)
                        : cooldown.FireRate;
                    next = (clock > next + Step ? clock : next) + gap;
                    last = clock;
                    schedule.Shots.Add(new HoldShot(clock, schedule.Shots.Count % 2));
                    if (gauge)
                    {
                        heat = Mathf.Min(heat + gauge.HeatAtSpin(spin), gauge.MaxHeat);
                        locked = heat >= gauge.MaxHeat;
                    }
                    else
                        locked = --ammo <= 0;
                    if (locked) schedule.LockT = clock;
                }

                schedule.Heat.Add(heat);
                schedule.Ammo.Add(ammo);
                clock += Step;
                if (spinUp > 0f)
                    spin = clock <= next + Step
                        ? Mathf.Min(1f, spin + Step / spinUp)
                        : Mathf.Max(0f, spin - Step / cooldown.SpinDownTime);

                if (gauge)
                {
                    var delay = locked ? gauge.OverheatPenaltyTime : gauge.CoolDownDelay;
                    if (heat <= 0f || clock < last + delay + Step * .5f) continue;
                    heat -= cooling;
                    if (heat <= cooling * .5f) heat = 0f;
                    if (!locked || heat > 0f) continue;
                    schedule.EndT = clock;
                    return true;
                }

                if (!locked) continue;
                reloadFor += Step;
                if (reloadFor < rounds.ReloadTime - Step * .5f) continue;
                schedule.EndT = Mathf.Max(clock, next);
                return true;
            }
            return false;
        }
    }
}
