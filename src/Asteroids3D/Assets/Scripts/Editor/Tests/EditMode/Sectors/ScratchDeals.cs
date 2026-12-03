using System;
using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    /// <summary>
    /// Dealt sectors for tests: the shipped run dealt in written order, a scratch copy of its first run sector with its
    /// own faction and pacing, or a visit staged on another layout. Every scratch object lands in the caller's
    /// trash list.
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

        /// <summary>
        /// A copy of the shipped first run sector on its own copied layout; <paramref name="bare"/> empties that layout's
        /// manifest, so dealing it checks nothing. Null arguments keep the shipped value.
        /// </summary>
        public static RunSector RunSector(List<Object> trash, string name, bool bare = false, Faction faction = null,
            LocaleSky[] locales = null, SectorPacing first = null, SectorPacing second = null, SectorPacing third = null)
        {
            var shipped = ShippedRun().Sectors[0];
            var sector = Object.Instantiate(shipped);
            trash.Add(sector.gameObject);
            sector.name = name;
            if (bare)
                sector.Layout.SetManifest(Array.Empty<AdoptedShip>(), Array.Empty<SectorSpawner>(), Array.Empty<SectorModule>());
            sector.Layout.SetIdentity(faction ? faction : shipped.Layout.Faction, shipped.Layout.StationDress);
            sector.Set(locales ?? shipped.Locales.ToArray(), first ? first : shipped.PacingAt(0),
                second ? second : shipped.PacingAt(1), third ? third : shipped.PacingAt(2));
            return sector;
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
            var sector = RunSector(trash, faction ? faction.name + "Sector" : "ScratchSector", true, faction,
                first: Pacing(trash, pacing));
            var run = SectorRun.Create(sector);
            trash.Add(run);
            return run.InOrder()[0];
        }

        /// <summary>The shipped first dealt sector restaged on a bare layout with <paramref name="pacing"/>.</summary>
        public static DealtSector Dealt(List<Object> trash, PacingBlock pacing) =>
            Shipped(0).Restaged(BareLayout(trash), pacing);

        /// <summary>
        /// <paramref name="dealt"/>'s position and locale staged on the scratch <paramref name="layout"/> with
        /// <paramref name="pacing"/>, the layout first given the dealt prefab's faction and station dress.
        /// </summary>
        public static DealtSector Restaged(this DealtSector dealt, Sector layout, PacingBlock pacing)
        {
            layout.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
            return SectorRun.Stage(layout, dealt.Position, dealt.Locale, pacing);
        }
    }
}
