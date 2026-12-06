using System;
using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sessions
{
    [CreateAssetMenu(fileName = "SectorRun", menuName = "Game/Sector Run")]
    public sealed class SectorRun : ScriptableObject
    {
        internal const int MostSectors = 3;

        [Tooltip("The sector prefabs a run flies, at most three, in the order it flies them. Each needs a faction and " +
                 "its own locales; a presented run draws each one's locale from its list, a headless run shows its first.")]
        [SerializeField] private Sector[] sectors = Array.Empty<Sector>();

        [Tooltip("On, each deal shuffles sector order, and a first-faction override stays pinned first while the rest shuffle. " +
                 "Off, the run flies the written story order.")]
        [SerializeField] private bool shuffleOrder;

        public IReadOnlyList<Sector> Sectors => sectors;

        public bool ShuffleOrder => shuffleOrder;

        public static SectorRun Create(params Sector[] sectors)
        {
            var run = CreateInstance<SectorRun>();
            run.sectors = sectors ?? throw new ArgumentNullException(nameof(sectors));
            return run;
        }

        public static SectorRun Create(bool shuffleOrder, params Sector[] sectors)
        {
            var run = Create(sectors);
            run.shuffleOrder = shuffleOrder;
            return run;
        }

        /// <param name="firstFactionId">When non-empty, the sector flying this faction lands first. The rest keep written order unless shuffle order is on, which shuffles them.</param>
        public IReadOnlyList<DealtSector> Deal(System.Random random, string firstFactionId = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            Check();
            var order = sectors.ToList();
            if (!string.IsNullOrEmpty(firstFactionId))
            {
                var index = order.FindIndex(sector =>
                    string.Equals(sector.Faction.id, firstFactionId, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                    throw new ArgumentException(
                        $"No sector in '{name}' flies faction '{firstFactionId}'. This run has: " +
                        $"{string.Join(", ", sectors.Select(sector => sector.Faction.id))}.", nameof(firstFactionId));
                var first = order[index];
                order.RemoveAt(index);
                order.Insert(0, first);
            }
            if (shuffleOrder)
            {
                var start = string.IsNullOrEmpty(firstFactionId) ? 0 : 1;
                for (var i = order.Count - 1; i > start; i--)
                {
                    var j = random.Next(start, i + 1);
                    var swap = order[j];
                    order[j] = order[i];
                    order[i] = swap;
                }
            }
            return order.Select((sector, position) =>
                Stage(sector, position, sector.Locales[random.Next(sector.Locales.Count)])).ToArray();
        }

        /// <summary>The headless deal: written order, each sector with its first locale.</summary>
        public IReadOnlyList<DealtSector> InOrder()
        {
            Check();
            return sectors.Select((sector, position) => Stage(sector, position, sector.Locales[0])).ToArray();
        }

        /// <summary>A visit no deal makes: a preview's picks and fixtures, on any layout with any locale.</summary>
        internal static DealtSector Stage(Sector layout, int position, LocaleSky locale) => new(layout, position, locale);

        /// <summary>The run's listing rules, then each sector staged at its written position, so every part's check runs.</summary>
        public void Check()
        {
            CheckListing();
            for (var position = 0; position < sectors.Length; position++)
            {
                var sector = sectors[position];
                try
                {
                    _ = Stage(sector, position, sector.Locales[0]);
                }
                catch (InvalidOperationException invalid)
                {
                    throw new InvalidOperationException(
                        $"Run '{name}': '{sector.name}' at position {position + 1}: {invalid.Message}", invalid);
                }
            }
        }

        /// <summary>The run's own rules, before any part's: how many sectors it lists, none empty or twice, each with a faction and its own locales, and no shared locale.</summary>
        internal void CheckListing()
        {
            if (sectors.Length > MostSectors)
                throw new InvalidOperationException($"Run '{name}' lists {sectors.Length} sectors; a run holds at most {MostSectors}.");
            var listed = new HashSet<Sector>();
            var localeOwners = new Dictionary<LocaleSky, Sector>();
            for (var i = 0; i < sectors.Length; i++)
            {
                var sector = sectors[i];
                if (!sector)
                    throw new InvalidOperationException($"Run '{name}' has an empty entry at {i + 1}.");
                if (!listed.Add(sector))
                    throw new InvalidOperationException($"Run '{name}' lists sector '{sector.name}' twice.");
                if (!sector.Faction)
                    throw new InvalidOperationException($"Run '{name}' lists sector '{sector.name}', which has no faction.");
                if (sector.Locales.Count == 0)
                    throw new InvalidOperationException($"Run '{name}' lists sector '{sector.name}', which lists no locales.");
                var own = new HashSet<LocaleSky>();
                foreach (var locale in sector.Locales)
                {
                    if (!locale)
                        throw new InvalidOperationException($"Run '{name}' lists sector '{sector.name}', which has an empty locale entry.");
                    if (!own.Add(locale))
                        throw new InvalidOperationException(
                            $"Run '{name}' lists sector '{sector.name}', which lists locale '{locale.name}' twice.");
                    if (localeOwners.TryGetValue(locale, out var owner))
                        throw new InvalidOperationException(
                            $"Run '{name}' deals locale '{locale.name}' to both '{owner.name}' and '{sector.name}'; " +
                            "a locale belongs to one sector.");
                    localeOwners[locale] = sector;
                }
            }
        }

        private void OnValidate() => Check();

#if UNITY_EDITOR
        internal const string SectorsField = nameof(sectors);
#endif
    }
}
