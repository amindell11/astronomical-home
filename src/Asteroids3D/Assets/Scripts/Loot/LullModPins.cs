using System;
using System.Collections.Generic;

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

        public IEnumerable<string> Tags()
        {
            var tagged = new List<(string name, string tag)>(pins.Count);
            foreach (var pair in pins)
            {
                if (pair.Value == LullModPin.Normal) continue;
                var state = pair.Value == LullModPin.Always ? "always" : "never";
                tagged.Add((pair.Key.name, "mod:" + pair.Key.name + "=" + state));
            }
            tagged.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var tags = new string[tagged.Count];
            for (var i = 0; i < tagged.Count; i++) tags[i] = tagged[i].tag;
            return tags;
        }
    }
}
