using Balance;
using System;
using System.Collections.Generic;
using AI.Scanning;
using Combat;
using Combat.Targeting;
using Combat.Weapons;
using Combat.Weapons.Mods;
using Loot;
using Movement;
using Ships.Command;
using Ships.Loadout;
using Ships.Mods;
using Ships.Status;
using UnityEngine;
using Substrate.Services.Projectiles;

namespace Ships.Weapons
{
    [DefaultExecutionOrder(-95)]
    public class WeaponsController : MonoBehaviour
    {
        [Stat, SerializeField] internal WeaponComponent primaryMount;
        [Stat, SerializeField] internal WeaponComponent secondaryMount;

        [Tooltip("The hull's centreline socket at the nose; single-fire weapons fire every shot from it.")]
        [SerializeField] internal Transform centreSocket;
        [Tooltip("The hull's left side socket; dual-fire weapons fire from it and the right one, by turns or together.")]
        [SerializeField] internal Transform leftSocket;
        [Tooltip("The hull's right side socket; dual-fire weapons fire from it and the left one, by turns or together.")]
        [SerializeField] internal Transform rightSocket;

        public WeaponComponent Primary { get; private set; }
        public WeaponComponent Secondary { get; private set; }

        public bool EnginesCut => (Primary && Primary.CutsEngines) || (Secondary && Secondary.CutsEngines);
        public bool ThrustersStalled => (Primary && Primary.StallsThrusters) || (Secondary && Secondary.StallsThrusters);
        public bool AssistPaused => (Primary && Primary.PausesFlightAssist) || (Secondary && Secondary.PausesFlightAssist);
        public float SpeedCapBoost => Mathf.Max(Primary ? Primary.SpeedCapBoost : 0f, Secondary ? Secondary.SpeedCapBoost : 0f);

        /// <summary>The equipped weapon prefabs (the loadout's weapon modules; see ShipLoadout).</summary>
        public WeaponComponent PrimaryMountPrefab => primaryMount;
        public WeaponComponent SecondaryMountPrefab => secondaryMount;

        /// <summary>The lock-on sensor carried by a mounted weapon (null when none); kept current across <see cref="Reequip"/> so consumers never scan the hierarchy.</summary>
        public LockOnSensor Sensor { get; private set; }

        public event Action<WeaponSlot> Fired;

        private WeaponContext context;
        private LullModStack mods;
        private Predicate<BehaviourMod> modFilter;
        private StatusEffects status;
        private Turret turret;
        private Quaternion centreAuthored, leftAuthored, rightAuthored;

        private void Awake()
        {
            RequireSocket(centreSocket, "Centre");
            RequireSocket(leftSocket, "Left");
            RequireSocket(rightSocket, "Right");
            centreAuthored = centreSocket.localRotation;
            leftAuthored = leftSocket.localRotation;
            rightAuthored = rightSocket.localRotation;
            RequireKinds(name, primaryMount, secondaryMount);
            Primary = ReplaceMount(WeaponSlot.Primary, null, primaryMount);
            Secondary = ReplaceMount(WeaponSlot.Secondary, null, secondaryMount);
            Sensor = FindMountSensor();
        }

        private void RequireSocket(Transform socket, string side)
        {
            if (!socket)
                throw new InvalidOperationException($"{name}: WeaponsController needs the hull's {side} socket (Hardpoints/{side}).");
        }

        public static WeaponSlot SlotFor(WeaponComponent item) => item.IsOrdnance ? WeaponSlot.Secondary : WeaponSlot.Primary;

        /// <summary>The slot rule: throws when a slot holds the wrong kind; an empty slot passes.</summary>
        public static void RequireKinds(string owner, WeaponComponent primary, WeaponComponent secondary)
        {
            RequireKind(owner, WeaponSlot.Primary, primary);
            RequireKind(owner, WeaponSlot.Secondary, secondary);
        }

        private static void RequireKind(string owner, WeaponSlot slot, WeaponComponent item)
        {
            if (!item || SlotFor(item) == slot) return;
            throw new InvalidOperationException(slot == WeaponSlot.Primary
                ? $"{owner}: the weapon slot ({slot}) takes a weapon, not the ordnance '{item.name}'."
                : $"{owner}: the ordnance slot ({slot}) takes an ordnance, not the weapon '{item.name}'.");
        }

        /// <summary>Mount swap (null = empty slot): unchanged slots keep their live instance, changed slots re-instantiate and the context refreshes in place so held references stay valid.</summary>
        public void Reequip(WeaponComponent newPrimary, WeaponComponent newSecondary)
        {
            RequireKinds(name, newPrimary, newSecondary);
            var changed = false;

            if (newPrimary != primaryMount)
            {
                primaryMount = newPrimary;
                Primary = ReplaceMount(WeaponSlot.Primary, Primary, newPrimary);
                changed = true;
            }
            if (newSecondary != secondaryMount)
            {
                secondaryMount = newSecondary;
                Secondary = ReplaceMount(WeaponSlot.Secondary, Secondary, newSecondary);
                changed = true;
            }

            if (changed)
            {
                context?.Refresh();
                Sensor = FindMountSensor();
                HandMods();
            }
        }

        /// <summary>Puts the run's weapon mods in force across <see cref="Reequip"/>; the bound ship calls it per change. A behaviour key lands only where <paramref name="filter"/>, when given, also accepts it.</summary>
        public void SetMods(LullModStack stack, Predicate<BehaviourMod> filter = null)
        {
            mods = stack;
            modFilter = filter;
            HandMods();
        }

        private void HandMods()
        {
            if (Primary) HandMods(Primary, primaryMount);
            if (Secondary) HandMods(Secondary, secondaryMount);
        }

        private void HandMods(WeaponComponent mount, WeaponComponent prefab)
        {
            mount.SetMods(mods?.For(mount, prefab) ?? WeaponMods.None);
            mount.Behaviours.Set(mods?.Behaviours(mod => mod.LandsOn(prefab) && (modFilter == null || modFilter(mod)))
                                 ?? Array.Empty<BehaviourMod>());
        }

        public bool Fits(WeaponMod mod) => Lands(mod.Fits);

        public bool Fits(BehaviourMod mod) => Lands((_, prefab) => mod.LandsOn(prefab));

        /// <summary>The mounted weapons <paramref name="mod"/> lands on, by display name, for the pick card.</summary>
        public string LandingNames(WeaponMod mod) => LandingNames(mod.Fits);

        public string LandingNames(BehaviourMod mod) => LandingNames((_, prefab) => mod.LandsOn(prefab));

        public Sprite LandingIcon(BehaviourMod mod) =>
            mod.LandsOn(primaryMount) ? Primary.HudIcon : mod.LandsOn(secondaryMount) ? Secondary.HudIcon : null;

        private bool Lands(Func<WeaponComponent, WeaponComponent, bool> lands) =>
            lands(Primary, primaryMount) || lands(Secondary, secondaryMount);

        private string LandingNames(Func<WeaponComponent, WeaponComponent, bool> lands)
        {
            var primary = lands(Primary, primaryMount) ? Primary.DisplayName : null;
            var secondary = lands(Secondary, secondaryMount) ? Secondary.DisplayName : null;
            if (primary != null && secondary != null)
                return primary == secondary ? primary : $"{primary} · {secondary}";
            return primary ?? secondary ?? string.Empty;
        }

        /// <summary>The only firing surface: producing an <see cref="IWeapons"/> actuator demands the live-projectile registry, so a fire path without one cannot compile. The actuator reads mounts through this controller, staying current across <see cref="Reequip"/>.</summary>
        public IWeapons Arm(IProjectileService projectiles) => new ArmedWeapons(this, projectiles);

        private sealed class ArmedWeapons : IWeapons
        {
            private readonly WeaponsController owner;
            private readonly IProjectileService projectiles;

            public ArmedWeapons(WeaponsController owner, IProjectileService projectiles)
            {
                this.owner = owner;
                this.projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles),
                    $"{owner.name}: arming weapons requires the live-projectile registry (composition supplies it at spawn).");
            }

            public void Fire(WeaponSlot slot, in WeaponCommand cmd)
            {
                if (!owner || !owner.enabled) return;
                var mount = owner.Mount(slot);
                if (!mount) return;
                if (!owner.status.CanFire)
                {
                    // A frozen charge would keep the engines cut and resume after the block.
                    if (mount.Charge) mount.Charge.Reset();
                    return;
                }
                owner.AimSockets(cmd.targetPoint);
                if (cmd.reload) mount.Reload();
                mount.HandleTrigger(in cmd, projectiles);
            }
        }

        private void RaisePrimaryFired() => Fired?.Invoke(WeaponSlot.Primary);

        private void RaiseSecondaryFired() => Fired?.Invoke(WeaponSlot.Secondary);

        private void AimSockets(Vector3 targetPoint)
        {
            turret.Aim(centreSocket, centreAuthored, targetPoint);
            turret.Aim(leftSocket, leftAuthored, targetPoint);
            turret.Aim(rightSocket, rightAuthored, targetPoint);
        }

        private WeaponComponent ReplaceMount(WeaponSlot slot, WeaponComponent current, WeaponComponent prefab)
        {
            Action raise = slot == WeaponSlot.Primary ? (Action)RaisePrimaryFired : RaiseSecondaryFired;
            if (current)
            {
                // Detach before the deferred Destroy so same-frame hierarchy queries can't find the outgoing mount.
                current.OnFire -= raise;
                current.transform.SetParent(null);
                Destroy(current.gameObject);
            }

            if (!prefab) return null;
            var mounted = Instantiate(prefab, transform);
            mounted.Initialize(centreSocket, leftSocket, rightSocket);
            mounted.OnFire += raise;
            return mounted;
        }

        /// <summary>The first mounted weapon's lock sensor (mount-scoped; sensors ride the mounts).</summary>
        private LockOnSensor FindMountSensor()
        {
            if (Primary && Primary.TryGetComponent(out LockOnSensor primarySensor)) return primarySensor;
            if (Secondary && Secondary.TryGetComponent(out LockOnSensor secondarySensor)) return secondarySensor;
            return null;
        }

        /// <summary>Supplies the ship pose used to build each slot's firing solution, the status that gates firing, and the Turret passive that swings the sockets to the aim point.</summary>
        public void Initialize(Func<Kinematics> pose, StatusEffects status, Turret turret)
        {
            this.status = status ?? throw new ArgumentNullException(nameof(status));
            this.turret = turret ?? throw new ArgumentNullException(nameof(turret));
            context = new WeaponContext(this, pose);
        }

        /// <summary>The slot-keyed read view handed to armed flights.</summary>
        public IWeaponContext Context => context;

        /// <summary>The slot-keyed display view handed to the HUD (same object, UI-facing surface).</summary>
        public IWeaponReadouts ReadoutContext => context;

        private WeaponComponent Mount(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => Primary,
            WeaponSlot.Secondary => Secondary,
            _ => null,
        };

        /// <summary>Tells both mounts the ship's keystone has just put it down at <paramref name="arrivalPosition"/>.</summary>
        public void NotifyKeystoneArrived(Vector3 arrivalPosition, IProjectileService projectiles)
        {
            if (!status.CanFire) return;
            if (Primary) Primary.OnKeystoneArrived(arrivalPosition, projectiles);
            if (Secondary) Secondary.OnKeystoneArrived(arrivalPosition, projectiles);
        }

        public void ResetSystem()
        {
            Primary?.Reset();
            Secondary?.Reset();
            Sensor?.ResetLock();
        }

        public void OnShipDeath()
        {
            ResetSystem();
        }

        /// <summary>Slot-keyed read view over the mounts; one ship-lifetime instance, refreshed in place on reequip so consumers hold the object, never per-mount state.</summary>
        private sealed class WeaponContext : IWeaponContext, IWeaponReadouts
        {
            private readonly WeaponsController owner;
            private readonly Func<Kinematics> pose;
            private Gunsight primarySight;
            private Gunsight secondarySight;
            private readonly List<WeaponSlot> slots = new(2);

            public WeaponContext(WeaponsController owner, Func<Kinematics> pose)
            {
                this.owner = owner;
                this.pose = pose;
                Refresh();
            }

            /// <summary>Rebuild the per-slot state from the currently mounted weapons.</summary>
            public void Refresh()
            {
                slots.Clear();
                primarySight = null;
                secondarySight = null;

                if (owner.Primary)
                {
                    primarySight = new Gunsight(owner.Primary, pose);
                    slots.Add(WeaponSlot.Primary);
                }
                if (owner.Secondary)
                {
                    secondarySight = new Gunsight(owner.Secondary, pose);
                    slots.Add(WeaponSlot.Secondary);
                }
            }

            public IReadOnlyList<WeaponSlot> Slots => slots;

            public float ProjectileSpeed(WeaponSlot slot) => owner.Mount(slot)?.ProjectileSpeed ?? 0f;

            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel)
            {
                var mount = owner.Mount(slot);
                return mount ? mount.AimPoint(in shooter, targetPos, targetVel) : targetPos;
            }

            public float? HoldRange(WeaponSlot slot)
            {
                var mount = owner.Mount(slot);
                return mount ? mount.HoldRange : null;
            }

            public int KeepOutCircles(WeaponSlot slot, Span<DetectedObstacle.PlaneCircle> circles)
            {
                var mount = owner.Mount(slot);
                return mount ? mount.KeepOutCircles(circles) : 0;
            }

            public bool CanFire => owner && owner.enabled && owner.status.CanFire;

            public bool AssistPaused => owner && owner.AssistPaused;

            public WeaponComponent Mount(WeaponSlot slot) => owner ? owner.Mount(slot) : null;

            public Gunsight Sight(WeaponSlot slot) => slot switch
            {
                WeaponSlot.Primary => primarySight,
                WeaponSlot.Secondary => secondarySight,
                _ => null,
            };

            public string DisplayName(WeaponSlot slot) => owner.Mount(slot)?.DisplayName ?? string.Empty;

            public Sprite Icon(WeaponSlot slot)
            {
                var mount = owner.Mount(slot);
                return mount ? mount.HudIcon : null;
            }

            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) =>
                owner.Mount(slot)?.Readouts ?? System.Array.Empty<IWeaponReadout>();
        }
    }
}
