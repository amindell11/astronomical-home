using System;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UI.Hangar.Displays.Range.Ordnance;

namespace UI.Hangar.Displays.Range
{
    internal static class RangeScenes
    {
        public static RangeScene For(WeaponComponent weapon, RangeLook look, RangeLane lane)
        {
            if (weapon is Lasers || weapon is Rippers)
                return new BoltScene(weapon, look, lane);
            if (weapon is Scatterguns)
                return new ScattergunScene(weapon, look, lane);
            if (weapon is Railguns)
                return new RailgunScene(weapon, look, lane);
            if (weapon is Missiles)
                return new MissilesScene(weapon, look, lane);
            if (weapon is Grenades)
                return new GrenadeScene(weapon, look, lane);
            if (weapon is IonMines)
                return new IonMineScene(weapon, look, lane);
            throw new InvalidOperationException($"{weapon.name} has no range scene.");
        }
    }
}
