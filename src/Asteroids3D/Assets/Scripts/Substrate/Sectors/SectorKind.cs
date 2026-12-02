using System;
using System.Collections.Generic;
using Asteroids.Spawning;
using Balance;
using Objectives;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sectors
{
    /// <summary>
    /// Where a sector is, as opposed to the <see cref="Sector"/> layout prefab. It names the faction
    /// fought there, the skies that place can draw, and the world look of those sectors.
    /// A run deals these across its slots.
    /// </summary>
    [CreateAssetMenu(fileName = "SectorKind", menuName = "Sector/Sector Kind")]
    public class SectorKind : ScriptableObject
    {
        [Tooltip("Who you fight in sectors of this kind: their ships, colours and hull palettes. The run deals this kind into a slot; the ships follow it.")]
        [Stat] public Faction faction;

        [Tooltip("Skies a sector of this kind can show. The run draws one per slot and will not repeat a sky in that run. " +
                 "Empty fails a presented run at load and names this kind. Two is the usual count, so both skies show up across runs.")]
        public LocaleSky[] locales = Array.Empty<LocaleSky>();

        [Header("Stations")]
        [Tooltip("How the find stations in sectors of this kind are dressed: a dressed model for each kind and the palettes they roll.")]
        public StationDress stationDress;

        [Header("Extraction")]
        [Tooltip("Optional jump gate placed at its prefab pose under the sector on arrival. " +
                 "It arms in place and launches along local +Y. Empty uses the sector's usual extraction zone.")]
        public FixedJumpGate fixedJumpGate;

        [Header("Scenery")]
        [Tooltip("Background rocks and wrecks drawn below the flight plane in sectors of this kind, seeded by each sector's asteroid field. Unset means no scenery. Visual only: never an obstacle or target.")]
        public SectorScenery scenery;

        [Header("Asteroids")]
        [Tooltip("The rocks sectors of this kind spawn, and the rocks they break into: their meshes, prefab, size, speed and spin ranges. Unset means the field's own stock rocks.")]
        public AsteroidSpawnSettings rocks;

        public static SectorKind For(Faction fought, params LocaleSky[] skies)
        {
            var kind = CreateInstance<SectorKind>();
            kind.faction = fought;
            kind.name = fought ? fought.name : "SectorKind";
            kind.locales = skies ?? Array.Empty<LocaleSky>();
            return kind;
        }

        public void CheckLocales()
        {
            if (!faction)
                throw new InvalidOperationException($"Sector kind '{name}' names no faction.");
            var listed = ListedLocales();
            if (listed.Count == 0)
                throw new InvalidOperationException($"Sector kind '{name}' lists no locales.");
            if (faction.localePalettes == null || faction.localePalettes.Length == 0) return;
            foreach (var locale in listed)
            {
                if (faction.Paints(locale)) continue;
                throw new InvalidOperationException(
                    $"Sector kind '{name}' draws '{locale.name}', which faction '{faction.name}' has no hull palette for.");
            }
        }

        public int LocaleCount => ListedLocales().Count;

        public List<LocaleSky> Drawable(HashSet<LocaleSky> used)
        {
            var drawable = new List<LocaleSky>();
            if (locales == null) return drawable;
            foreach (var locale in locales)
            {
                if (!locale || used.Contains(locale) || drawable.Contains(locale)) continue;
                drawable.Add(locale);
            }
            return drawable;
        }

        private List<LocaleSky> ListedLocales()
        {
            var listed = new List<LocaleSky>();
            if (locales == null) return listed;
            foreach (var locale in locales)
            {
                if (!locale)
                    throw new InvalidOperationException($"Sector kind '{name}' has an empty locale entry.");
                if (!listed.Contains(locale)) listed.Add(locale);
            }
            return listed;
        }

        private void OnValidate() => CheckLocales();
    }
}
