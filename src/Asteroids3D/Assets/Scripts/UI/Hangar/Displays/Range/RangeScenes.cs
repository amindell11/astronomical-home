using Combat.Weapons;
using Combat.Weapons.Arsenal;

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
            return new PlainScene(weapon, look, lane);
        }
    }
}
