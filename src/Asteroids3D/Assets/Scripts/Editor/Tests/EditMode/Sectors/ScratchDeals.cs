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
    /// Dealt sectors for tests: the shipped run dealt in written order, a scratch copy of its first sector with its
    /// own faction and locales, or a visit staged on another layout. Every scratch object lands in the caller's
    /// trash list.
    /// </summary>
    internal static class ScratchDeals
    {
        internal const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";

        public static SectorRun ShippedRun() => AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);

        public static DealtSector Shipped(int position) => ShippedRun().InOrder()[position];

        /// <summary>Every sector prefab an authored run flies, once each.</summary>
        public static string[] RunSectorPaths() => AssetDatabase.FindAssets($"t:{nameof(SectorRun)}")
            .Select(guid => AssetDatabase.LoadAssetAtPath<SectorRun>(AssetDatabase.GUIDToAssetPath(guid)))
            .SelectMany(run => run.Sectors)
            .Distinct()
            .Select(sector => AssetDatabase.GetAssetPath(sector))
            .ToArray();

        /// <summary>A sector with no parts, so dealing to it checks nothing.</summary>
        public static Sector BareLayout(List<Object> trash, string name = "BareSector")
        {
            var root = new GameObject(name);
            trash.Add(root);
            root.SetActive(false);
            return root.AddComponent<Sector>();
        }

        /// <summary>
        /// A copy of the shipped first sector, its parts' settings included; <paramref name="bare"/> empties its
        /// manifest, so dealing it checks nothing. Null arguments keep the shipped value.
        /// </summary>
        public static Sector RunSector(List<Object> trash, string name, bool bare = false, Faction faction = null,
            LocaleSky[] locales = null)
        {
            var shipped = ShippedRun().Sectors[0];
            var sector = Object.Instantiate(shipped);
            trash.Add(sector.gameObject);
            sector.name = name;
            if (bare)
                sector.SetManifest(Array.Empty<AdoptedShip>(), Array.Empty<SectorSpawner>(), Array.Empty<SectorModule>());
            sector.SetIdentity(faction ? faction : shipped.Faction, shipped.StationDress,
                locales ?? shipped.Locales.ToArray());
            return sector;
        }

        /// <summary>A dealt sector on a bare layout flying <paramref name="faction"/>.</summary>
        public static DealtSector Dealt(List<Object> trash, Faction faction)
        {
            var sector = RunSector(trash, faction ? faction.name + "Sector" : "ScratchSector", true, faction);
            var run = SectorRun.Create(sector);
            trash.Add(run);
            return run.InOrder()[0];
        }

        /// <summary>
        /// <paramref name="dealt"/>'s position and locale staged on the scratch <paramref name="layout"/>, the layout
        /// first given the dealt prefab's faction and station dress.
        /// </summary>
        public static DealtSector Restaged(this DealtSector dealt, Sector layout)
        {
            layout.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
            return SectorRun.Stage(layout, dealt.Position, dealt.Locale);
        }
    }
}
