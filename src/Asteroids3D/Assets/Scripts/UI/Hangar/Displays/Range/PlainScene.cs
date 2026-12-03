using Combat.Weapons;
using Combat.Weapons.Arsenal;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal sealed class PlainScene : RangeScene
    {
        public PlainScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
            : base(weapon, look, lane)
        {
        }

        public override float SimLength => 1f;
        public override float Dead0 => 1f;
        public override float Compress => 1f;

        public override RangeReach Reach()
        {
            switch (Weapon)
            {
                case Railguns railguns:
                    return Labelled(railguns.BeamRange);
                case Missiles missiles:
                    return Labelled(missiles.projectilePrefab.Reach);
                case Grenades grenades:
                    return Labelled(grenades.Range);
                case Scatterguns scatterguns:
                    return Labelled(scatterguns.Range);
                default:
                    return RangeReach.None;
            }
        }

        public override void DrawLane(RangeInk ink, float t, float tau)
        {
        }

        public override void DrawReadout(RangeReadouts readouts, float t)
        {
            switch (Weapon)
            {
                case Railguns:
                    readouts.Ramp("CHARGE", 0f, false);
                    return;
                case Scatterguns scatterguns:
                    var shells = scatterguns.Rounds.MaxAmmo;
                    readouts.Pips("SHELLS", shells, shells, 0f, 13f, 19f);
                    return;
                case Missiles missiles:
                    var missilesLeft = missiles.Rounds.MaxAmmo;
                    readouts.Pips("MISSILES", missilesLeft, missilesLeft, 0f, 26f, 34f);
                    return;
                case Grenades grenades:
                    var charges = grenades.Rounds.MaxAmmo;
                    readouts.Pips("CHARGES", charges, charges, 0f, 22f, 30f);
                    return;
                case IonMines mines:
                    var mineCount = mines.Rounds.MaxAmmo;
                    readouts.Pips("MINES", mineCount, mineCount, 0f, 22f, 30f);
                    return;
            }
        }

        public override string Caution(float t) => null;

        private static RangeReach Labelled(float units) =>
            new(units, Mathf.RoundToInt(units).ToString());
    }
}
