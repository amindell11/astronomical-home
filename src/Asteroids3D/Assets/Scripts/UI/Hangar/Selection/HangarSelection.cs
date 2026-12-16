using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Weapons;

namespace UI.Hangar.Selection
{
    /// <summary>
    /// The hangar's picks, written into the pending loadout. A ship that is neither the starter nor
    /// earned can still be shown, and launch is refused while it is selected. Changing the ship
    /// reseeds both weapons from that ship's mounts, independently of which weapon slot is shown.
    /// </summary>
    public sealed class HangarSelection
    {
        private readonly ShipLoadout loadout;
        private readonly Ship starter;
        private readonly Func<Ship, bool> earned;
        private readonly List<Ship> ships;
        private readonly List<WeaponComponent> weapons;
        private readonly List<WeaponComponent> ordnance;

        public HangarSelection(ItemSubset offer, ShipLoadout loadout, Func<Ship, bool> earned)
        {
            if (offer && offer.ships is { Length: > 0 } && !offer.starter)
                throw new InvalidOperationException(
                    $"Hangar offer '{offer.name}' offers ships but names no starter.");

            this.loadout = loadout;
            this.earned = earned;
            starter = offer ? offer.starter : null;
            ships = Present(offer ? offer.ships : null);
            var pool = Present(offer ? offer.weapons : null);
            weapons = pool.FindAll(weapon => WeaponsController.SlotFor(weapon) == WeaponSlot.Primary);
            ordnance = pool.FindAll(weapon => WeaponsController.SlotFor(weapon) == WeaponSlot.Secondary);

            if (ShipLocked) Reseed(starter);
        }

        public WeaponSlot ShownWeaponSlot { get; private set; } = WeaponSlot.Primary;
        public WeaponComponent ShownWeapon => ShownWeaponSlot == WeaponSlot.Secondary ? Ordnance : Weapon;

        public IReadOnlyList<Ship> Ships => ships;
        public Ship Ship => loadout.Ship;
        public WeaponComponent Weapon => loadout.PrimaryWeapon;
        public WeaponComponent Ordnance => loadout.SecondaryWeapon;
        public bool ShipLocked => starter && Ship != starter && !earned(Ship);
        public bool CanLaunch => !ShipLocked;

        public event Action Changed;
        public event Action<Ship, int> ShipChanged;
        public event Action OptionChanged;
        public event Action WeaponChanged;

        public void Refresh() => Changed?.Invoke();

        public void SelectWeapon(WeaponSlot slot)
        {
            if (slot == ShownWeaponSlot) return;
            ShownWeaponSlot = slot;
            Changed?.Invoke();
        }

        public void StepShip(int step)
        {
            if (!Cycle(ships, loadout.Ship, step, out var ship)) return;
            Reseed(ship);
            ShipChanged?.Invoke(ship, step);
            OptionChanged?.Invoke();
            Changed?.Invoke();
        }

        public void StepWeapon(int step)
        {
            switch (ShownWeaponSlot)
            {
                case WeaponSlot.Primary:
                    if (!Cycle(weapons, loadout.PrimaryWeapon, step, out var weapon)) return;
                    loadout.PrimaryWeapon = weapon;
                    break;
                case WeaponSlot.Secondary:
                    if (!Cycle(ordnance, loadout.SecondaryWeapon, step, out var picked)) return;
                    loadout.SecondaryWeapon = picked;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(ShownWeaponSlot), ShownWeaponSlot, null);
            }
            WeaponChanged?.Invoke();
            OptionChanged?.Invoke();
            Changed?.Invoke();
        }

        public string WeaponLabel(WeaponSlot slot) => slot switch
        {
            WeaponSlot.Primary => Weapon ? Weapon.DisplayName : "None",
            WeaponSlot.Secondary => Ordnance ? Ordnance.DisplayName : "None",
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
        };

        private void Reseed(Ship ship)
        {
            loadout.Ship = ship;
            var mounts = ship.Weapons;
            loadout.PrimaryWeapon = mounts ? mounts.PrimaryMountPrefab : null;
            loadout.SecondaryWeapon = mounts ? mounts.SecondaryMountPrefab : null;
        }

        // A pick from outside the offer enters at the end the step points to.
        private static bool Cycle<T>(List<T> options, T current, int step, out T next) where T : UnityEngine.Object
        {
            next = null;
            if (options.Count == 0) return false;
            var index = options.IndexOf(current);
            if (index < 0 && step < 0) index = options.Count;
            index = (index + step) % options.Count;
            if (index < 0) index += options.Count;
            next = options[index];
            return true;
        }

        private static List<T> Present<T>(T[] offered) where T : UnityEngine.Object =>
            offered == null ? new List<T>() : offered.Where(item => item).ToList();
    }
}
