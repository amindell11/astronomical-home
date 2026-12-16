using System;
using System.Collections.Generic;
using System.Linq;

namespace Loot
{
    public sealed class LullModPins
    {
        private readonly Dictionary<LullMod, LullModPin> pins = new();

        public LullModPin Get(LullMod mod) =>
            pins.TryGetValue(mod, out var pin) ? pin : LullModPin.Normal;

        public void Set(LullMod mod, LullModPin pin)
        {
            if (pin == LullModPin.Normal) pins.Remove(mod);
            else pins[mod] = pin;
        }

        public List<LullMod> Offer(IReadOnlyList<LullMod> pool, Func<LullMod, bool> eligible, int count,
            Func<int, int> randomBelow)
        {
            var always = LootOffers.Draw(pool, mod => Get(mod) == LullModPin.Always && eligible(mod), count,
                randomBelow);
            var normal = LootOffers.Draw(pool, mod => Get(mod) == LullModPin.Normal && eligible(mod),
                count - always.Count, randomBelow);
            always.AddRange(normal);
            return always;
        }

        public IEnumerable<string> Tags() => pins
            .OrderBy(pin => pin.Key.name, StringComparer.Ordinal)
            .Select(pin => $"mod:{pin.Key.name}={(pin.Value == LullModPin.Always ? "always" : "never")}");
    }
}
