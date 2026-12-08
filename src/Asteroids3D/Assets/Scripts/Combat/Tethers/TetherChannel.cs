using System.Collections.Generic;

namespace Combat.Tethers
{
    /// <summary>The live tethers a ship is an end of. Whoever forms a tether binds it on each hooked ship and releases it when the tether drops, so a ship reads only tethers that still pull.</summary>
    public sealed class TetherChannel
    {
        private readonly List<Tether> live = new();

        public IReadOnlyList<Tether> Live => live;

        public void Bind(Tether tether) => live.Add(tether);

        public void Release(Tether tether) => live.Remove(tether);
    }
}
