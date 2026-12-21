using System;

namespace Game.Moments.Finds
{
    public sealed class CacheClaimed : SectorMoment
    {
        public const string CacheSlot = "cache-claimed";

        /// <summary>The rolled bonus's fixed key: damage, fire-rate, shield or hull.</summary>
        public string Bonus { get; }

        public CacheClaimed(int sector, string bonus) : base(CacheSlot, sector)
        {
            if (string.IsNullOrEmpty(bonus)) throw new ArgumentException("A cache claim names its bonus.", nameof(bonus));
            Bonus = bonus;
            Fact("bonus", bonus);
        }
    }
}
