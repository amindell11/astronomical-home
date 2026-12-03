using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>
    /// Dealt sectors for tests: the shipped run dealt in written order, or a copy of its first run sector
    /// on a bare layout with its own faction and pacing. Every copy lands in the caller's trash list.
    /// </summary>
    internal static class ScratchDeals
    {
        internal const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";

        public static SectorRun ShippedRun() => AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);

        public static DealtSector Shipped(int position) => ShippedRun().InOrder()[position];

        /// <summary>A sector with no parts, so dealing to it checks nothing.</summary>
        public static Sector BareLayout(List<Object> trash, string name = "BareSector")
        {
            var root = new GameObject(name);
            trash.Add(root);
            root.SetActive(false);
            return root.AddComponent<Sector>();
        }

        /// <summary>A copy of the shipped first run sector; null arguments keep its own value.</summary>
        public static RunSector RunSector(List<Object> trash, string name, Sector layout = null, Faction faction = null,
            LocaleSky[] skies = null, SectorPacing first = null, SectorPacing second = null, SectorPacing third = null)
        {
            var shipped = ShippedRun().Sectors[0];
            var copy = Object.Instantiate(shipped);
            copy.name = name;
            trash.Add(copy.gameObject);
            copy.Set(layout ? layout : copy.Layout, faction ? faction : shipped.Faction, skies ?? shipped.Skies.ToArray(),
                first ? first : shipped.PacingAt(0), second ? second : shipped.PacingAt(1),
                third ? third : shipped.PacingAt(2));
            return copy;
        }

        public static SectorPacing Pacing(List<Object> trash, PacingBlock block, string name = "ScratchPacing")
        {
            var pacing = ScriptableObject.CreateInstance<SectorPacing>();
            pacing.name = name;
            pacing.block = block;
            trash.Add(pacing);
            return pacing;
        }

        /// <summary>A dealt sector on a bare layout flying <paramref name="faction"/> with <paramref name="pacing"/>.</summary>
        public static DealtSector Dealt(List<Object> trash, Faction faction, PacingBlock pacing)
        {
            var layout = BareLayout(trash);
            var sector = RunSector(trash, faction ? faction.name + "Sector" : "ScratchSector", layout, faction,
                first: Pacing(trash, pacing));
            var run = SectorRun.Create(sector);
            trash.Add(run);
            return run.InOrder()[0];
        }

        /// <summary>The shipped first dealt sector on a bare layout with <paramref name="pacing"/>.</summary>
        public static DealtSector Dealt(List<Object> trash, PacingBlock pacing) =>
            Shipped(0).With(BareLayout(trash), pacing);
    }
}
