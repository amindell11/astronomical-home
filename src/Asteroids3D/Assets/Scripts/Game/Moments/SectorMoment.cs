using System.Collections.Generic;
using System.Globalization;

namespace Game.Moments
{
    /// <summary>A moment in one sector of the run. The sector is always a fact; a subclass adds its own.</summary>
    public abstract class SectorMoment : IRunMoment
    {
        private readonly Dictionary<string, string> facts = new();

        protected SectorMoment(string slot, int sector)
        {
            Slot = slot;
            Sector = sector;
            Fact("sector", sector);
        }

        /// <summary>1-based.</summary>
        public int Sector { get; }
        public string Slot { get; }
        public IReadOnlyDictionary<string, string> Facts => facts;

        protected void Fact(string name, string value) => facts.Add(name, value);

        protected void Fact(string name, int value) => Fact(name, value.ToString(CultureInfo.InvariantCulture));
    }
}
