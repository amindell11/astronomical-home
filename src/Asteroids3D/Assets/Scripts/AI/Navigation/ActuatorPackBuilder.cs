using AI.Navigation.MPC;
using AI.Strategy;
using Combat.Projectiles;
using Combat.Targeting;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using Movement;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Substrate;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Navigation
{
    /// <summary>
    /// AI-side adapter that reads neutral gameplay state from mounted weapons, keystones, and
    /// ship status to assemble a Burst-blittable <see cref="ActuatorPack"/> paired with the exact
    /// unscaled base <see cref="Dynamics"/> for coupled MPC rollouts. Keeps solver concepts out of
    /// gameplay components and guarantees rollout scaling matches live modifiers.
    /// </summary>
    internal static class ActuatorPackBuilder
    {
        public static ActuatorPack Build(
            IWeaponContext weapons,
            Keystone keystone,
            in Dynamics navigatorDynamics,
            bool hasAnchor,
            bool engagePrimary,
            bool engageSecondary,
            KeystoneUse keystoneUse,
            bool canUseKeystone,
            float targetRadius,
            float targetMass,
            float fireConfidence,
            out Dynamics? mpcBaseDynamics)
        {
            mpcBaseDynamics = null;
            if (!hasAnchor) return default;

            var stealth = keystone as Stealth;
            var pack = new ActuatorPack
            {
                targetRadius = Mathf.Max(targetRadius, 1.2f),
                targetMass = targetMass,
                fireConfidence = Mathf.Clamp01(fireConfidence > 0f ? fireConfidence : 1f),
            };

            if (weapons != null)
            {
                var canFire = weapons.CanFire;
                if (canFire)
                {
                    if (engagePrimary)
                        pack.primary = DescribeWeapon(weapons.Mount(WeaponSlot.Primary),
                            stealth ? stealth.BreaksConcealment(WeaponSlot.Primary) : true);
                    if (engageSecondary)
                        pack.secondary = DescribeWeapon(weapons.Mount(WeaponSlot.Secondary),
                            stealth ? stealth.BreaksConcealment(WeaponSlot.Secondary) : true);
                }

                var slots = weapons.Slots;
                var hazardCount = 0;
                for (var s = 0; s < slots.Count && hazardCount < ActuatorPack.MaxHazards; s++)
                    AppendLiveHazards(weapons.Mount(slots[s]), ref pack, ref hazardCount);
                pack.hazardCount = (byte)hazardCount;
            }

            if (keystone)
            {
                var allowFreshTrigger = canUseKeystone && keystoneUse != KeystoneUse.Hold;
                var alreadyEngaged = keystone.Active || keystone.HoldsThrottle;
                if (allowFreshTrigger || alreadyEngaged)
                {
                    pack.keystone = DescribeKeystone(keystone, allowFreshTrigger,
                        allowFreshTrigger && keystoneUse == KeystoneUse.Press, out var activeSpd, out var activeThr, out var activeMan);
                    if (pack.keystone.active != 0 && pack.keystone.isActiveNow != 0
                        && (!Mathf.Approximately(activeSpd, 1f) || !Mathf.Approximately(activeThr, 1f) || !Mathf.Approximately(activeMan, 1f)))
                    {
                        mpcBaseDynamics = navigatorDynamics.Scaled(
                            1f / Mathf.Max(activeSpd, 0.01f),
                            1f / Mathf.Max(activeThr, 0.01f),
                            1f / Mathf.Max(activeMan, 0.01f));
                    }
                }
            }

            return pack;
        }

        private static ActuatorSpec DescribeWeapon(WeaponComponent mount, bool breaksConcealment)
        {
            if (!mount) return default;
            var breaks = breaksConcealment ? (byte)1 : (byte)0;

            var lasers = mount as Lasers;
            if (lasers)
            {
                var heat = lasers.Heat;
                var maxH = heat ? heat.MaxHeat : 0f;
                var stress = heat ? (heat.Overheated ? 1f : heat.HeatPct) : 0f;
                var perShot = maxH > 0f ? heat.HeatPerShot / maxH : 0.1f;
                var recov = maxH > 0f ? heat.EffectiveCoolingRate / maxH : 0.5f;
                var cooldown = lasers.CooldownCondition;
                var cadence = cooldown ? Mathf.Max(cooldown.SecondsBetweenShots, 0.05f) : 0.2f;
                var scale = Mathf.Max(lasers.RecoveryScale, 0.01f);
                var isVenting = lasers.Venting;
                return new ActuatorSpec
                {
                    resourceKind = heat ? ResourceKind.Heat : ResourceKind.None,
                    active = 1,
                    canTriggerNow = lasers.CanFire() && !isVenting ? (byte)1 : (byte)0,
                    needsLos = 1,
                    breaksConcealment = breaks,
                    overheated = heat && heat.Overheated ? (byte)1 : (byte)0,
                    usesVenting = heat ? (byte)1 : (byte)0,
                    venting = isVenting ? (byte)1 : (byte)0,
                    damage = lasers.BaseDamage,
                    projectileSpeed = lasers.ProjectileSpeed,
                    maxRange = lasers.FireRange,
                    halfConeRad = lasers.FireAngleTolerance * Mathf.Deg2Rad,
                    chargeThrustScale = 1f,
                    activeThrustScale = 1f,
                    activeSpeedScale = 1f,
                    activeManeuverabilityScale = 1f,
                    activeShotDamageScale = 1f,
                    exposureScale = 1f,
                    resourceStress = stress,
                    stressPerUse = perShot,
                    recoveryPerSec = recov,
                    coolDownDelay = heat ? heat.CoolDownDelay / scale : 0f,
                    coolDelayRemaining = heat ? heat.CoolDelayRemaining : 0f,
                    overheatPenaltyTime = heat ? heat.OverheatPenaltyTime / scale : 0f,
                    ventTo = heat ? lasers.VentTo : -1f,
                    cooldownRemaining = cooldown ? cooldown.CooldownRemaining : 0f,
                    cadenceSeconds = cadence,
                };
            }

            var rippers = mount as Rippers;
            if (rippers)
            {
                var spec = DefaultWeaponSpec(breaks, rippers.CanFire());
                spec.needsLos = 1;
                spec.damage = rippers.BaseDamage;
                spec.projectileSpeed = rippers.ProjectileSpeed;
                spec.maxRange = rippers.FireRange;
                spec.halfConeRad = rippers.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, rippers.Rounds, rippers.CooldownCondition, rippers.RecoveryScale, 0.04f, 0.08f);
                return spec;
            }

            var scatter = mount as Scatterguns;
            if (scatter)
            {
                var spec = DefaultWeaponSpec(breaks, scatter.CanFire());
                spec.needsLos = 1;
                spec.damage = scatter.BaseDamage;
                spec.projectileSpeed = scatter.ProjectileSpeed;
                spec.spreadRad = scatter.SpreadDegrees * Mathf.Deg2Rad;
                spec.maxRange = scatter.FireRange;
                spec.halfConeRad = scatter.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, scatter.Rounds, scatter.CooldownCondition, scatter.RecoveryScale, 0.1f, 0.45f);
                return spec;
            }

            var cannon = mount as Cannons;
            if (cannon)
            {
                var spec = DefaultWeaponSpec(breaks, cannon.CanFire());
                spec.needsLos = 1;
                spec.damage = cannon.BaseDamage;
                spec.projectileSpeed = cannon.ProjectileSpeed;
                spec.maxRange = cannon.FireRange;
                spec.halfConeRad = cannon.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, null, cannon.CooldownCondition, cannon.RecoveryScale, 0.5f, 2.5f);
                return spec;
            }

            var rail = mount as Railguns;
            if (rail)
            {
                var charge = rail.ChargeCondition;
                var cooldown = rail.CooldownCondition;
                var canStart = !cooldown || cooldown.CanFire();
                var charging = charge && charge.ChargePct > 0f;
                var fullCharge = charge ? charge.FullChargeTime : 0f;
                var cadence = cooldown ? Mathf.Max(cooldown.SecondsBetweenShots, 0.5f) : 2.5f;
                return new ActuatorSpec
                {
                    resourceKind = ResourceKind.None,
                    active = 1,
                    canTriggerNow = canStart ? (byte)1 : (byte)0,
                    isChargingNow = charging ? (byte)1 : (byte)0,
                    isActiveNow = charging ? (byte)1 : (byte)0,
                    needsLos = 1,
                    breaksConcealment = breaks,
                    damage = rail.BaseDamage,
                    projectileSpeed = 0f,
                    beamRadius = rail.BeamRadius,
                    maxRange = rail.FireRange,
                    halfConeRad = rail.StartAngle * Mathf.Deg2Rad,
                    breakAngleRad = rail.BreakAngle * Mathf.Deg2Rad,
                    commitPoint = rail.CommitPoint,
                    chargeTime = fullCharge,
                    chargeRemaining = charging ? fullCharge * (1f - charge.ChargePct) : 0f,
                    chargeThrustScale = 0f,
                    activeThrustScale = 1f,
                    activeSpeedScale = 1f,
                    activeManeuverabilityScale = 1f,
                    activeShotDamageScale = 1f,
                    exposureScale = 1f,
                    ventTo = -1f,
                    resourceStress = cooldown ? cooldown.CooldownPercentage : 0f,
                    stressPerUse = 1f,
                    recoveryPerSec = 1f / cadence,
                    cooldownRemaining = cooldown ? cooldown.CooldownRemaining : 0f,
                    chargeProgress = charge ? charge.ChargePct : 0f,
                    cadenceSeconds = cadence,
                };
            }

            var mines = mount as IonMines;
            if (mines)
            {
                var spec = DefaultWeaponSpec(breaks, mines.CanFire());
                var prefab = mines.ProjectilePrefab;
                spec.needsLos = 0;
                spec.dropsHazard = 1;
                spec.maxRange = mines.LayRange;
                spec.halfConeRad = Mathf.PI;
                spec.hazardRadius = mines.BlastRadius;
                spec.hazardTriggerRadius = prefab ? prefab.ProximityRadius : mines.BlastRadius;
                spec.hazardArmTime = prefab ? prefab.ArmingTime : 0.5f;
                spec.hazardDropGap = prefab ? prefab.DropGap : 1.5f;
                spec.hazardValue = 40f + mines.StallSeconds * 15f;
                PopulateRounds(ref spec, mines.Rounds, mines.CooldownCondition, mines.RecoveryScale, 1f, 3f);
                return spec;
            }

            var grenades = mount as Grenades;
            if (grenades)
            {
                var spec = DefaultWeaponSpec(breaks, grenades.ActiveChargeCount == 0 && grenades.CanFire());
                var prefab = grenades.ProjectilePrefab;
                var dmg = grenades.BaseBlastDamage;
                spec.needsLos = 1;
                spec.dropsHazard = 1;
                spec.damage = dmg;
                spec.projectileSpeed = prefab ? prefab.LaunchSpeed : 25f;
                spec.minRange = grenades.MinLobDistance;
                spec.maxRange = grenades.Range;
                spec.halfConeRad = 25f * Mathf.Deg2Rad;
                spec.hazardRadius = grenades.BlastRadius;
                spec.hazardTriggerRadius = grenades.BlastRadius;
                spec.hazardArmTime = prefab ? prefab.armingTime : 0.6f;
                spec.hazardValue = dmg;
                PopulateRounds(ref spec, grenades.Rounds, grenades.CooldownCondition, grenades.RecoveryScale, 1f, 2.5f);
                return spec;
            }

            // Only Yank and Trawl are planned; Pin and Whip ropes are not.
            var harpoons = mount as Harpoons;
            if (harpoons)
            {
                var mode = harpoons.EffectiveMode;
                if (mode != HarpoonMode.Yank && mode != HarpoonMode.Trawl) return default;
                var idle = !harpoons.InFlight && !harpoons.HasPendingYank && harpoons.Tether == null;
                var spec = DefaultWeaponSpec(breaks, idle && harpoons.CanFire());
                spec.needsLos = 1;
                spec.projectileSpeed = harpoons.ProjectileSpeed;
                spec.maxRange = harpoons.FireRange;
                spec.halfConeRad = harpoons.FireAngleTolerance * Mathf.Deg2Rad;
                if (mode == HarpoonMode.Yank)
                {
                    spec.yankImpulse = harpoons.YankImpulse;
                    spec.yankDelay = harpoons.YankDelaySeconds;
                    spec.yankEnginesOut = harpoons.YankEnginesOutSeconds;
                }
                else
                {
                    spec.yankImpulse = 0f;
                    spec.yankDelay = 0f;
                    // Discount max hold time to ~35% for stretch breaks; no yank pull on the rollout.
                    spec.yankEnginesOut = (1f - harpoons.TrawlThrustScale) * harpoons.TrawlSpec.MaxSeconds * 0.35f;
                }
                PopulateRounds(ref spec, harpoons.Rounds, harpoons.CooldownCondition, harpoons.RecoveryScale, 0.5f, 2f);
                // Hold the rollout's next shot while the cable is live so one horizon cannot double-credit two trawls.
                if (mode == HarpoonMode.Trawl)
                    spec.cadenceSeconds = Mathf.Max(spec.cadenceSeconds, harpoons.TrawlSpec.MaxSeconds);
                return spec;
            }

            var missiles = mount as Missiles;
            if (missiles)
            {
                var spec = DefaultWeaponSpec(breaks, missiles.CanFire());
                var tc = missiles.TargetingComputer;
                var lockedReady = tc && tc.State == LockState.Locked && tc.LockedFor >= missiles.AiLockWindUp;
                spec.needsLos = lockedReady ? (byte)0 : (byte)1;
                spec.damage = missiles.BaseDamage;
                spec.projectileSpeed = 35f;
                spec.maxRange = lockedReady ? 1000f : missiles.FallbackRange;
                spec.halfConeRad = lockedReady ? Mathf.PI : missiles.FallbackAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, missiles.Rounds, missiles.CooldownCondition, missiles.RecoveryScale, 0.5f, 1.5f);
                return spec;
            }

            return default;
        }

        private static ActuatorSpec DefaultWeaponSpec(byte breaksConcealment, bool canTrigger) => new()
        {
            active = 1,
            canTriggerNow = canTrigger ? (byte)1 : (byte)0,
            breaksConcealment = breaksConcealment,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            ventTo = -1f,
        };

        private static void PopulateRounds(ref ActuatorSpec spec, Rounds rounds, Cooldown cooldown,
            float recoveryScale, float minCadence, float fallbackCadence)
        {
            var maxAmmo = rounds ? Mathf.Max(1, rounds.MaxAmmo) : 1;
            var ammo = rounds ? rounds.AmmoCount : 1;
            var reloadTime = rounds && rounds.ReloadTime > 0f
                ? rounds.ReloadTime / Mathf.Max(recoveryScale, 0.1f)
                : 0f;
            var nextRem = rounds ? rounds.NextRoundRemaining : 0f;
            var kind = !rounds || rounds.Refill == Rounds.RefillMode.Magazine
                ? ResourceKind.Magazine
                : rounds.Refill == Rounds.RefillMode.Sequential
                    ? ResourceKind.Sequential
                    : ResourceKind.PerRound;
            var cdLeft = Mathf.Max(ammo <= 0 && kind == ResourceKind.Magazine ? nextRem : 0f,
                cooldown ? cooldown.CooldownRemaining : 0f);
            var cadence = cooldown ? Mathf.Max(cooldown.SecondsBetweenShots, minCadence) : fallbackCadence;

            spec.resourceKind = kind;
            spec.resourceStress = ammo <= 0 ? 1f : 1f - ammo / (float)maxAmmo;
            spec.stressPerUse = 1f / maxAmmo;
            spec.recoveryPerSec = kind != ResourceKind.Magazine && reloadTime > 0f ? (1f / maxAmmo) / reloadTime : 0f;
            spec.reloadTime = reloadTime;
            spec.nextRoundRemaining = nextRem;
            spec.ammoCount = ammo;
            spec.maxAmmo = maxAmmo;
            spec.cooldownRemaining = cdLeft;
            spec.cadenceSeconds = cadence;
        }

        private static void AppendLiveHazards(WeaponComponent mount, ref ActuatorPack pack, ref int count)
        {
            if (!mount || count >= ActuatorPack.MaxHazards) return;

            var mines = mount as IonMines;
            if (mines && mines.LiveMine)
            {
                var mine = mines.LiveMine;
                var p = GamePlane.WorldPointToPlane(mine.transform.position);
                pack.SetHazard(count++, new TacticalHazard
                {
                    position = new float2(p.x, p.y),
                    radius = mines.BlastRadius,
                    triggerRadius = mine.ProximityRadius,
                    armingRemaining = Mathf.Max(0f, mine.ArmingTime - mine.SinceLaunch),
                    expiryRemaining = Mathf.Max(0.05f, mine.FuseTime - mine.SinceLaunch),
                    value = 40f + mines.StallSeconds * 15f,
                });
                return;
            }

            var grenades = mount as Grenades;
            if (grenades)
            {
                var dmg = grenades.BaseBlastDamage;
                foreach (var transient in grenades.LiveTransients)
                {
                    if (count >= ActuatorPack.MaxHazards) break;
                    if (!transient) continue;
                    var charge = transient as Grenade;
                    var p = charge
                        ? GamePlane.WorldPointToPlane(charge.TargetPoint)
                        : GamePlane.WorldPointToPlane(transient.transform.position);
                    pack.SetHazard(count++, new TacticalHazard
                    {
                        position = new float2(p.x, p.y),
                        radius = grenades.BlastRadius,
                        triggerRadius = grenades.BlastRadius,
                        armingRemaining = charge ? Mathf.Max(charge.ArmingRemaining, charge.RemainingFlightTime) : 0f,
                        expiryRemaining = charge ? 0f : 0.25f,
                        value = dmg,
                    });
                }
            }
        }

        private static ActuatorSpec DescribeKeystone(Keystone keystone, bool allowFreshTrigger, bool forceTrigger,
            out float activeSpd, out float activeThr, out float activeMan)
        {
            activeSpd = 1f;
            activeThr = 1f;
            activeMan = 1f;
            var canTrigger = allowFreshTrigger && keystone.Ready ? (byte)1 : (byte)0;
            var force = forceTrigger && keystone.Ready ? (byte)1 : (byte)0;

            var ram = keystone as RamDash;
            if (ram)
            {
                var launchSpeed = ram.ImpulseMagnitude / Mathf.Max(ram.HostBaseMass, 1f);
                var physicsReach = Mathf.Max(10f,
                    launchSpeed * ram.WindowDuration + 0.5f * ram.SurgeAcceleration * ram.WindowDuration * ram.WindowDuration + ram.HostRadius * 2f);
                if (ram.IsRamLive) activeSpd = ram.SurgeSpeedScale;
                return new ActuatorSpec
                {
                    active = 1,
                    canTriggerNow = canTrigger,
                    forceTrigger = force,
                    isChargingNow = ram.IsBraking ? (byte)1 : (byte)0,
                    launchesNextStep = ram.LaunchesNextStep ? (byte)1 : (byte)0,
                    isActiveNow = ram.IsRamLive ? (byte)1 : (byte)0,
                    needsLos = 1,
                    breaksConcealment = 1,
                    seeksContact = 1,
                    damage = ram.ShipDamage,
                    maxRange = physicsReach,
                    halfConeRad = ram.SightAngle * Mathf.Deg2Rad,
                    chargeTime = ram.BrakeDuration,
                    chargeRemaining = ram.BrakeRemaining,
                    activeTime = ram.WindowDuration,
                    activeRemaining = ram.ActiveRemaining,
                    chargeThrustScale = 0f,
                    // The live ram's thrust force pushes its raised mass.
                    activeThrustScale = 1f / ram.LiveMassScale,
                    activeSpeedScale = ram.SurgeSpeedScale,
                    activeManeuverabilityScale = 1f,
                    activeShotDamageScale = 1f,
                    exposureScale = 0.25f,
                    launchImpulse = ram.ImpulseMagnitude,
                    surgeAcceleration = ram.SurgeAcceleration,
                    launchDir = ram.IsRamLive ? new float2(ram.LaunchDirection.x, ram.LaunchDirection.y) : default,
                    ventTo = -1f,
                    resourceStress = ram.CooldownPct,
                    stressPerUse = 1f,
                    recoveryPerSec = ram.Cooldown > 0f ? 1f / ram.Cooldown : 0.2f,
                    cooldownRemaining = ram.CooldownRemaining,
                };
            }

            var stealth = keystone as Stealth;
            if (stealth)
            {
                if (stealth.Active)
                {
                    activeSpd = stealth.WindowSpeedScale;
                    activeThr = stealth.WindowThrustScale;
                }
                return new ActuatorSpec
                {
                    active = 1,
                    canTriggerNow = canTrigger,
                    forceTrigger = force,
                    isActiveNow = stealth.Active ? (byte)1 : (byte)0,
                    activeTime = stealth.Window,
                    activeRemaining = stealth.ActiveRemaining,
                    chargeThrustScale = 1f,
                    activeThrustScale = stealth.WindowThrustScale,
                    activeSpeedScale = stealth.WindowSpeedScale,
                    activeManeuverabilityScale = 1f,
                    activeShotDamageScale = stealth.AmbushDamageScale,
                    exposureScale = 0f,
                    ventTo = -1f,
                    resourceStress = stealth.CooldownPct,
                    stressPerUse = 1f,
                    recoveryPerSec = stealth.Cooldown > 0f ? 1f / stealth.Cooldown : 0.2f,
                    cooldownRemaining = stealth.CooldownRemaining,
                };
            }

            var overdrive = keystone as Overdrive;
            if (overdrive)
            {
                if (overdrive.Active)
                {
                    activeSpd = overdrive.WindowSpeedScale;
                    activeThr = overdrive.WindowThrustScale;
                    activeMan = overdrive.WindowManeuverabilityScale;
                }
                return new ActuatorSpec
                {
                    active = 1,
                    canTriggerNow = canTrigger,
                    forceTrigger = force,
                    isActiveNow = overdrive.Active ? (byte)1 : (byte)0,
                    activeTime = overdrive.Window,
                    activeRemaining = overdrive.ActiveRemaining,
                    chargeThrustScale = 1f,
                    activeThrustScale = overdrive.WindowThrustScale,
                    activeSpeedScale = overdrive.WindowSpeedScale,
                    activeManeuverabilityScale = overdrive.WindowManeuverabilityScale,
                    activeShotDamageScale = 1f,
                    exposureScale = 1f,
                    ventTo = -1f,
                    resourceStress = overdrive.CooldownPct,
                    stressPerUse = 1f,
                    recoveryPerSec = overdrive.Cooldown > 0f ? 1f / overdrive.Cooldown : 0.2f,
                    cooldownRemaining = overdrive.CooldownRemaining,
                };
            }

            return default;
        }
    }
}
