using System;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Ships;
using UI.Hangar.Displays.Range.Ordnance;

namespace UI.Hangar.Displays.Range
{
    internal static class RangeScenes
    {
        public static RangeScene For(WeaponComponent weapon, Ship shooter, RangeLook look, RangeLane lane)
        {
            if (!weapon) throw new ArgumentNullException(nameof(weapon));
            if ((weapon as Lasers) || (weapon as Rippers))
                return new BoltScene(weapon, look, lane);
            var cannon = weapon as Cannons;
            if (cannon)
                return new CannonScene(cannon, shooter, look, lane);
            if (weapon as Scatterguns)
                return new ScattergunScene(weapon, look, lane);
            if (weapon as Railguns)
                return new RailgunScene(weapon, look, lane);
            if (weapon as Missiles)
                return new MissilesScene(weapon, look, lane);
            if (weapon as Grenades)
                return new GrenadeScene(weapon, look, lane);
            if (weapon as IonMines)
                return new IonMineScene(weapon, look, lane);
            if (weapon as Harpoons)
                return new HarpoonScene(weapon, look, lane);
            throw new InvalidOperationException($"{weapon.name} has no range scene.");
        }
    }
}
