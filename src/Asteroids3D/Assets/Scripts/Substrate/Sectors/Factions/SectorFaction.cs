using System.Collections;
using Substrate.Sectors.Elements;
using Substrate.Services.Locales;

namespace Substrate.Sectors.Factions
{
    public class SectorFaction : SectorModule
    {
        /// <summary>The faction this sector's wave director, hunt and elite fly; the dealt sector's, from this module's setup on.</summary>
        public Faction Faction { get; private set; }

        /// <summary>The locale the dealt sector shows, which the faction dresses its ships for.</summary>
        public LocaleSky Locale { get; private set; }

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            Faction = ctx.Dealt.Faction;
            Locale = ctx.Dealt.Locale;
            yield break;
        }

#if UNITY_EDITOR
        internal void Bind(Faction faction) => Faction = faction;
#endif
    }
}
