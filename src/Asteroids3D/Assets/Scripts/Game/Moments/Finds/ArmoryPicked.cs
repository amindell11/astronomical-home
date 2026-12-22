using Combat.Weapons;

namespace Game.Moments.Finds
{
    public sealed class ArmoryPicked : SectorMoment
    {
        public const string PickSlot = "armory-pick";

        public ArmoryPicked(int sector, WeaponComponent weapon) : base(PickSlot, sector) =>
            Fact("weapon", weapon.DisplayName);
    }
}
