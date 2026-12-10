using System;
using System.Collections.Generic;
using System.Globalization;
using Substrate.Sectors.Elements.Stations;

namespace Game.Moments.Finds
{
    public sealed class RepairCrewCalled : IHeardMoment
    {
        private readonly RepairCall call;

        public string Slot { get; }
        public IReadOnlyDictionary<string, string> Facts { get; }
        public bool StillDue => call.Due;

        /// <param name="sector">1-based.</param>
        public RepairCrewCalled(RepairCall call, int sector)
        {
            this.call = call ?? throw new ArgumentNullException(nameof(call));
            Slot = SlotFor(call.Reason);
            Facts = new Dictionary<string, string>
            {
                ["sector"] = sector.ToString(CultureInfo.InvariantCulture),
            };
        }

        public void Heard(float readSeconds) => call.Heard(readSeconds);

        public static string SlotFor(RepairCallReason reason) => reason switch
        {
            RepairCallReason.VisitComplete => "repair-visit-complete",
            RepairCallReason.WaveInterrupted => "repair-wave-interrupted",
            RepairCallReason.WaveClosed => "repair-wave-closed",
            RepairCallReason.PostEliteClosed => "repair-post-elite-closed",
            RepairCallReason.LastPlate => "repair-last-plate",
            RepairCallReason.ArrivedEmpty => "repair-arrived-empty",
            RepairCallReason.ReturnedEmpty => "repair-returned-empty",
            RepairCallReason.LingeringEmpty => "repair-lingering-empty",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason,
                $"No line slot for repair call '{reason}'."),
        };
    }
}
