using System;
using Combat.Weapons;

namespace UI.Hangar.Displays.Range
{
    internal readonly struct RangeReach
    {
        public bool Drawn { get; }
        public float To { get; }
        public string Label { get; }

        public RangeReach(float to, string label)
        {
            Drawn = true;
            To = to;
            Label = label;
        }

        public static RangeReach None => default;
    }

    /// <summary>
    /// One weapon's picture on the range glass: its reach, the range lane, the readout and a caution
    /// word. Built from the weapon prefab when that weapon is shown.
    /// </summary>
    internal abstract class RangeScene
    {
        protected RangeScene(WeaponComponent weapon, RangeLook look, RangeLane lane)
        {
            if (!weapon) throw new ArgumentNullException(nameof(weapon));
            if (!look) throw new ArgumentNullException(nameof(look));
            if (lane == null) throw new ArgumentNullException(nameof(lane));
            Weapon = weapon;
            Look = look;
            Lane = lane;
        }

        protected WeaponComponent Weapon { get; }
        protected RangeLook Look { get; }
        protected RangeLane Lane { get; }

        public abstract float SimLength { get; }
        public abstract float Dead0 { get; }
        public abstract float Compress { get; }

        public float ShownLength(float compress) => Dead0 + (SimLength - Dead0) / compress;

        public float ToSim(float tau, float compress) =>
            tau <= Dead0 ? tau : Dead0 + (tau - Dead0) * compress;

        public abstract RangeReach Reach();

        public abstract void DrawLane(RangeInk ink, float t, float tau);

        public abstract void DrawReadout(RangeReadouts readouts, float t);

        public abstract string Caution(float t);
    }
}
