using System;
using Substrate.Sectors.Elements.Stations;

namespace Game.Moments.Finds
{
    public sealed class RepairCrewCalled : SectorMoment, IHeardMoment
    {
        private readonly RepairCall call;

        public bool StillDue => call.Due;

        public RepairCrewCalled(RepairCall call, int sector) : base(SlotFor(call.Reason), sector) => this.call = call;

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
