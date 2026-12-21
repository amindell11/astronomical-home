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

            var pack = new ActuatorPack
            {
                targetRadius = Mathf.Max(targetRadius, 1.2f),
                targetMass = targetMass,
                fireConfidence = Mathf.Clamp01(fireConfidence > 0f ? fireConfidence : 1f),
            };

            if (weapons != null)
            {
                var stealth = keystone as Stealth;
                if (weapons.CanFire && engagePrimary)
                    pack.primary = DescribeWeapon(weapons.Mount(WeaponSlot.Primary),
                        !stealth || stealth.BreaksConcealment(WeaponSlot.Primary));
                if (weapons.CanFire && engageSecondary)
                    pack.secondary = DescribeWeapon(weapons.Mount(WeaponSlot.Secondary),
                        !stealth || stealth.BreaksConcealment(WeaponSlot.Secondary));

                var slots = weapons.Slots;
                for (var s = 0; s < slots.Count; s++)
                    AppendLiveHazards(weapons.Mount(slots[s]), ref pack);
            }

            if (keystone)
            {
                var allowFreshTrigger = canUseKeystone && keystoneUse != KeystoneUse.Hold;
                if (allowFreshTrigger || keystone.Active || keystone.HoldsThrottle)
                {
                    var spec = DescribeKeystone(keystone, allowFreshTrigger, allowFreshTrigger && keystoneUse == KeystoneUse.Press);
                    pack.keystone = spec;
                    // A live ram scales its hull's mass, not the thrust the navigator reads.
                    var thrustScale = spec.seeksContact != 0 ? 1f : spec.activeThrustScale;
                    if (spec.isActiveNow != 0 && (!Mathf.Approximately(spec.activeSpeedScale, 1f)
                        || !Mathf.Approximately(thrustScale, 1f) || !Mathf.Approximately(spec.activeManeuverabilityScale, 1f)))
                    {
                        mpcBaseDynamics = navigatorDynamics.Scaled(
                            1f / Mathf.Max(spec.activeSpeedScale, 0.01f),
                            1f / Mathf.Max(thrustScale, 0.01f),
                            1f / Mathf.Max(spec.activeManeuverabilityScale, 0.01f));
                    }
                }
            }

            return pack;
        }

        private static ActuatorSpec DescribeWeapon(WeaponComponent mount, bool breaksConcealment)
        {
            if (!mount) return default;
            var spec = BaseSpec(mount.CanFire());
            spec.needsLos = 1;
            spec.breaksConcealment = breaksConcealment ? (byte)1 : (byte)0;
            spec.projectileSpeed = mount.ProjectileSpeed;
            spec.maxRange = mount.FireRange;

            var lasers = mount as Lasers;
            if (lasers)
            {
                var heat = lasers.Heat;
                var cooldown = lasers.CooldownCondition;
                var scale = Mathf.Max(lasers.RecoveryScale, 0.01f);
                var isVenting = lasers.Venting;
                spec.resourceKind = ResourceKind.Heat;
                if (isVenting) spec.canTriggerNow = 0;
                spec.overheated = heat.Overheated ? (byte)1 : (byte)0;
                spec.usesVenting = 1;
                spec.venting = isVenting ? (byte)1 : (byte)0;
                spec.damage = lasers.BaseDamage;
                spec.halfConeRad = lasers.FireAngleTolerance * Mathf.Deg2Rad;
                spec.resourceStress = heat.Overheated ? 1f : heat.HeatPct;
                spec.stressPerUse = heat.HeatPerShot / heat.MaxHeat;
                spec.recoveryPerSec = heat.EffectiveCoolingRate / heat.MaxHeat;
                spec.coolDownDelay = heat.CoolDownDelay / scale;
                spec.coolDelayRemaining = heat.CoolDelayRemaining;
                spec.overheatPenaltyTime = heat.OverheatPenaltyTime / scale;
                spec.ventTo = lasers.VentTo;
                spec.cooldownRemaining = cooldown.CooldownRemaining;
                spec.cadenceSeconds = Mathf.Max(cooldown.SecondsBetweenShots, 0.05f);
                return spec;
            }

            var rippers = mount as Rippers;
            if (rippers)
            {
                spec.damage = rippers.BaseDamage;
                spec.halfConeRad = rippers.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, rippers.Rounds, rippers.CooldownCondition, rippers.RecoveryScale, 0.04f);
                return spec;
            }

            var scatter = mount as Scatterguns;
            if (scatter)
            {
                spec.damage = scatter.BaseDamage;
                spec.spreadRad = scatter.SpreadDegrees * Mathf.Deg2Rad;
                spec.halfConeRad = scatter.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, scatter.Rounds, scatter.CooldownCondition, scatter.RecoveryScale, 0.1f);
                return spec;
            }

            var cannon = mount as Cannons;
            if (cannon)
            {
                spec.damage = cannon.BaseDamage;
                spec.halfConeRad = cannon.FireAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, null, cannon.CooldownCondition, cannon.RecoveryScale, 0.5f);
                return spec;
            }

            var rail = mount as Railguns;
            if (rail)
            {
                var charge = rail.ChargeCondition;
                var cooldown = rail.CooldownCondition;
                var charging = charge.ChargePct > 0f;
                spec.canTriggerNow = cooldown.CanFire() ? (byte)1 : (byte)0;
                spec.isChargingNow = spec.isActiveNow = charging ? (byte)1 : (byte)0;
                spec.damage = rail.BaseDamage;
                spec.beamRadius = rail.BeamRadius;
                spec.halfConeRad = rail.StartAngle * Mathf.Deg2Rad;
                spec.breakAngleRad = rail.BreakAngle * Mathf.Deg2Rad;
                spec.commitPoint = rail.CommitPoint;
                spec.chargeTime = charge.FullChargeTime;
                spec.chargeRemaining = charging ? charge.FullChargeTime * (1f - charge.ChargePct) : 0f;
                spec.chargeThrustScale = 0f;
                spec.resourceStress = cooldown.CooldownPercentage;
                spec.stressPerUse = 1f;
                spec.cooldownRemaining = cooldown.CooldownRemaining;
                spec.chargeProgress = charge.ChargePct;
                spec.cadenceSeconds = Mathf.Max(cooldown.SecondsBetweenShots, 0.5f);
                spec.recoveryPerSec = 1f / spec.cadenceSeconds;
                return spec;
            }

            var mines = mount as IonMines;
            if (mines)
            {
                var prefab = mines.ProjectilePrefab;
                spec.needsLos = 0;
                spec.dropsHazard = 1;
                spec.halfConeRad = Mathf.PI;
                spec.hazardRadius = mines.BlastRadius;
                spec.hazardTriggerRadius = prefab.ProximityRadius;
                spec.hazardArmTime = prefab.ArmingTime;
                spec.hazardDropGap = prefab.DropGap;
                spec.hazardValue = MineValue(mines);
                PopulateRounds(ref spec, mines.Rounds, mines.CooldownCondition, mines.RecoveryScale, 1f);
                return spec;
            }

            var grenades = mount as Grenades;
            if (grenades)
            {
                var prefab = grenades.ProjectilePrefab;
                if (grenades.ActiveChargeCount > 0) spec.canTriggerNow = 0;
                spec.dropsHazard = 1;
                spec.damage = grenades.BaseBlastDamage;
                spec.projectileSpeed = prefab.LaunchSpeed;
                spec.minRange = grenades.MinLobDistance;
                spec.halfConeRad = 25f * Mathf.Deg2Rad;
                spec.hazardRadius = grenades.BlastRadius;
                spec.hazardTriggerRadius = grenades.BlastRadius;
                spec.hazardArmTime = prefab.armingTime;
                spec.hazardValue = grenades.BaseBlastDamage;
                PopulateRounds(ref spec, grenades.Rounds, grenades.CooldownCondition, grenades.RecoveryScale, 1f);
                return spec;
            }

            // Only Yank and Trawl are planned; Pin and Whip ropes are not.
            var harpoons = mount as Harpoons;
            if (harpoons)
            {
                var mode = harpoons.EffectiveMode;
                if (mode != HarpoonMode.Yank && mode != HarpoonMode.Trawl) return default;
                if (harpoons.InFlight || harpoons.HasPendingYank || harpoons.Tether != null) spec.canTriggerNow = 0;
                spec.halfConeRad = harpoons.FireAngleTolerance * Mathf.Deg2Rad;
                if (mode == HarpoonMode.Yank)
                {
                    spec.yankImpulse = harpoons.YankImpulse;
                    spec.yankDelay = harpoons.YankDelaySeconds;
                    spec.yankEnginesOut = harpoons.YankEnginesOutSeconds;
                }
                else
                {
                    // Discount max hold time to ~35% for stretch breaks; no yank pull on the rollout.
                    spec.yankEnginesOut = (1f - harpoons.TrawlThrustScale) * harpoons.TrawlSpec.MaxSeconds * 0.35f;
                }
                PopulateRounds(ref spec, harpoons.Rounds, harpoons.CooldownCondition, harpoons.RecoveryScale, 0.5f);
                // Hold the rollout's next shot while the cable is live so one horizon cannot double-credit two trawls.
                if (mode == HarpoonMode.Trawl)
                    spec.cadenceSeconds = Mathf.Max(spec.cadenceSeconds, harpoons.TrawlSpec.MaxSeconds);
                return spec;
            }

            var missiles = mount as Missiles;
            if (missiles)
            {
                var tc = missiles.TargetingComputer;
                var lockedReady = tc && tc.State == LockState.Locked && tc.LockedFor >= missiles.AiLockWindUp;
                if (lockedReady) spec.needsLos = 0;
                spec.damage = missiles.BaseDamage;
                spec.projectileSpeed = 35f;
                spec.maxRange = lockedReady ? 1000f : missiles.FallbackRange;
                spec.halfConeRad = lockedReady ? Mathf.PI : missiles.FallbackAngleTolerance * Mathf.Deg2Rad;
                PopulateRounds(ref spec, missiles.Rounds, missiles.CooldownCondition, missiles.RecoveryScale, 0.5f);
                return spec;
            }

            return default;
        }

        private static float MineValue(IonMines mines) => 40f + mines.StallSeconds * 15f;

        private static ActuatorSpec BaseSpec(bool canTrigger) => new()
        {
            active = 1,
            canTriggerNow = canTrigger ? (byte)1 : (byte)0,
            chargeThrustScale = 1f,
            activeThrustScale = 1f,
            activeSpeedScale = 1f,
            activeManeuverabilityScale = 1f,
            activeShotDamageScale = 1f,
            exposureScale = 1f,
            ventTo = -1f,
        };

        private static void PopulateRounds(ref ActuatorSpec spec, Rounds rounds, Cooldown cooldown,
            float recoveryScale, float minCadence)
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
                cooldown.CooldownRemaining);

            spec.resourceKind = kind;
            spec.resourceStress = ammo <= 0 ? 1f : 1f - ammo / (float)maxAmmo;
            spec.stressPerUse = 1f / maxAmmo;
            spec.recoveryPerSec = kind != ResourceKind.Magazine && reloadTime > 0f ? (1f / maxAmmo) / reloadTime : 0f;
            spec.reloadTime = reloadTime;
            spec.nextRoundRemaining = nextRem;
            spec.ammoCount = ammo;
            spec.maxAmmo = maxAmmo;
            spec.cooldownRemaining = cdLeft;
            spec.cadenceSeconds = Mathf.Max(cooldown.SecondsBetweenShots, minCadence);
        }

        private static void AppendLiveHazards(WeaponComponent mount, ref ActuatorPack pack)
        {
            var mines = mount as IonMines;
            if (mines && mines.LiveMine)
            {
                var mine = mines.LiveMine;
                var p = GamePlane.WorldPointToPlane(mine.transform.position);
                pack.AddHazard(new TacticalHazard
                {
                    position = new float2(p.x, p.y),
                    radius = mines.BlastRadius,
                    triggerRadius = mine.ProximityRadius,
                    armingRemaining = Mathf.Max(0f, mine.ArmingTime - mine.SinceLaunch),
                    expiryRemaining = Mathf.Max(0.05f, mine.FuseTime - mine.SinceLaunch),
                    value = MineValue(mines),
                });
            }

            var grenades = mount as Grenades;
            if (grenades)
            {
                foreach (var transient in grenades.LiveTransients)
                {
                    var charge = transient as Grenade;
                    var p = charge
                        ? GamePlane.WorldPointToPlane(charge.TargetPoint)
                        : GamePlane.WorldPointToPlane(transient.transform.position);
                    pack.AddHazard(new TacticalHazard
                    {
                        position = new float2(p.x, p.y),
                        radius = grenades.BlastRadius,
                        triggerRadius = grenades.BlastRadius,
                        armingRemaining = charge ? Mathf.Max(charge.ArmingRemaining, charge.RemainingFlightTime) : 0f,
                        expiryRemaining = charge ? 0f : 0.25f,
                        value = grenades.BaseBlastDamage,
                    });
                }
            }
        }

        private static ActuatorSpec DescribeKeystone(Keystone keystone, bool allowFreshTrigger, bool forceTrigger)
        {
            var spec = BaseSpec(allowFreshTrigger && keystone.Ready);
            spec.forceTrigger = forceTrigger && keystone.Ready ? (byte)1 : (byte)0;
            spec.isActiveNow = keystone.Active ? (byte)1 : (byte)0;
            spec.resourceStress = keystone.CooldownPct;
            spec.stressPerUse = 1f;
            spec.recoveryPerSec = keystone.Cooldown > 0f ? 1f / keystone.Cooldown : 0.2f;
            spec.cooldownRemaining = keystone.CooldownRemaining;

            var ram = keystone as RamDash;
            if (ram)
            {
                var launchSpeed = ram.ImpulseMagnitude / Mathf.Max(ram.HostBaseMass, 1f);
                spec.isChargingNow = ram.IsBraking ? (byte)1 : (byte)0;
                spec.launchesNextStep = ram.LaunchesNextStep ? (byte)1 : (byte)0;
                spec.needsLos = 1;
                spec.breaksConcealment = 1;
                spec.seeksContact = 1;
                spec.damage = ram.ShipDamage;
                spec.maxRange = Mathf.Max(10f,
                    launchSpeed * ram.WindowDuration + 0.5f * ram.SurgeAcceleration * ram.WindowDuration * ram.WindowDuration + ram.HostRadius * 2f);
                spec.halfConeRad = ram.SightAngle * Mathf.Deg2Rad;
                spec.chargeTime = ram.BrakeDuration;
                spec.chargeRemaining = ram.BrakeRemaining;
                spec.activeTime = ram.WindowDuration;
                spec.activeRemaining = ram.ActiveRemaining;
                spec.chargeThrustScale = 0f;
                // The live ram's thrust force pushes its raised mass.
                spec.activeThrustScale = 1f / ram.LiveMassScale;
                spec.activeSpeedScale = ram.SurgeSpeedScale;
                spec.exposureScale = 0.25f;
                spec.launchImpulse = ram.ImpulseMagnitude;
                spec.surgeAcceleration = ram.SurgeAcceleration;
                if (ram.Active) spec.launchDir = new float2(ram.LaunchDirection.x, ram.LaunchDirection.y);
                return spec;
            }

            var stealth = keystone as Stealth;
            if (stealth)
            {
                spec.activeTime = stealth.Window;
                spec.activeRemaining = stealth.ActiveRemaining;
                spec.activeThrustScale = stealth.WindowThrustScale;
                spec.activeSpeedScale = stealth.WindowSpeedScale;
                spec.activeShotDamageScale = stealth.AmbushDamageScale;
                spec.exposureScale = 0f;
                return spec;
            }

            var overdrive = keystone as Overdrive;
            if (overdrive)
            {
                spec.activeTime = overdrive.Window;
                spec.activeRemaining = overdrive.ActiveRemaining;
                spec.activeThrustScale = overdrive.WindowThrustScale;
                spec.activeSpeedScale = overdrive.WindowSpeedScale;
                spec.activeManeuverabilityScale = overdrive.WindowManeuverabilityScale;
                return spec;
            }

            return default;
        }
    }
}
