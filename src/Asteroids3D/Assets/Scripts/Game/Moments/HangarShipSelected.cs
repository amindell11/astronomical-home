using System;
using System.Collections.Generic;

namespace Game.Moments
{
    public sealed class HangarShipSelected : IRunMoment
    {
        public string Chassis { get; }
        public string Slot => SlotFor(Chassis);
        public IReadOnlyDictionary<string, string> Facts { get; }

        public HangarShipSelected(string chassis)
        {
            if (string.IsNullOrWhiteSpace(chassis))
                throw new ArgumentException("A hangar ship line names its chassis.", nameof(chassis));
            Chassis = chassis;
            Facts = new Dictionary<string, string> { ["ship"] = Chassis };
        }

        public static string SlotFor(string chassis) => "hangar.ship-selected." + chassis.ToLowerInvariant();
    }
}
