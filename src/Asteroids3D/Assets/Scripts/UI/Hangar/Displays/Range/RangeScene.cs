using Combat.Weapons;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// One weapon's picture on the range glass: the range lane, the readout and a caution word.
    /// Built from the weapon prefab when that weapon is shown.
    /// </summary>
    internal abstract class RangeScene
    {
        protected RangeScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
        {
            Weapon = weapon;
            Look = look;
            Lane = lane;
        }

        protected WeaponComponent Weapon { get; }
        protected RangeLook Look { get; }
        protected RangeLane Lane { get; }

        public float SimLength { get; protected set; }
        public float Dead0 { get; protected set; }
        public float Compress { get; protected set; }

        public float ShownLength(float compress) => Dead0 + (SimLength - Dead0) / compress;

        public float ToSim(float tau, float compress) =>
            tau <= Dead0 ? tau : Dead0 + (tau - Dead0) * compress;

        public abstract void DrawLane(RangeInk ink, float t, float tau);

        public abstract void DrawReadout(RangeReadouts readouts, float t);

        public virtual string Caution(float t) => null;

        protected static float Smooth(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * (3f - 2f * value);
        }
    }
}
