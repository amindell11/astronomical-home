using Combat.Weapons;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Presentation;
using Ships.Weapons;
using UnityEngine;

namespace Substrate.Sectors.Factions
{
    public readonly struct FactionRank
    {
        public readonly Ship ship;
        public readonly WeaponComponent kit;
        public readonly Flight pilot;
        public readonly Material[] hull;
        public readonly ShipPalettes palettes;

        public ShipLoadout Loadout => WeaponsController.SlotFor(kit) == WeaponSlot.Secondary
            ? new ShipLoadout(ship, null, kit)
            : new ShipLoadout(ship, kit, null);

        public FactionRank Wielding(WeaponComponent kit) => new(ship, kit, pilot, hull, palettes);

        public FactionRank(Ship ship, WeaponComponent kit, Flight pilot, Material[] hull,
            ShipPalettes palettes = null)
        {
            this.ship = ship;
            this.kit = kit;
            this.pilot = pilot;
            this.hull = hull;
            this.palettes = palettes;
        }
    }
}
