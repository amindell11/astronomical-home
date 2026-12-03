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
        private const int MostSectors = 3;

        private static DealKey dealKey;

        [Tooltip("The run sectors a run deals, at most three. A presented run shuffles them into positions and draws " +
                 "each one's sky; a headless run flies them in this order with each one's first sky.")]
        [SerializeField] private RunSector[] sectors = Array.Empty<RunSector>();

        public IReadOnlyList<RunSector> Sectors => sectors;

        private static DealKey Key
        {
            get
            {
                if (dealKey == null) DealKey.Issue();
                return dealKey;
            }
        }

        public static SectorRun Create(params RunSector[] sectors)
        {
            var run = CreateInstance<SectorRun>();
            run.sectors = sectors ?? throw new ArgumentNullException(nameof(sectors));
            return run;
        }

        /// <param name="firstFactionId">When non-empty, the sector flying this faction lands first.</param>
        public IReadOnlyList<DealtSector> Deal(System.Random random, string firstFactionId = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            Check();
            var order = sectors.ToArray();
            for (var i = order.Length - 1; i > 0; i--)
            {
                var pick = random.Next(i + 1);
                (order[i], order[pick]) = (order[pick], order[i]);
            }
            if (!string.IsNullOrEmpty(firstFactionId))
            {
                var index = Array.FindIndex(order,
                    sector => string.Equals(sector.Layout.Faction.id, firstFactionId, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                    throw new ArgumentException(
                        $"No run sector in '{name}' flies faction '{firstFactionId}'. This run has: " +
                        $"{string.Join(", ", sectors.Select(sector => sector.Layout.Faction.id))}.", nameof(firstFactionId));
                (order[index], order[0]) = (order[0], order[index]);
            }
            var dealt = new DealtSector[order.Length];
            for (var i = 0; i < order.Length; i++)
                dealt[i] = Visit(order[i], i, order[i].Locales[random.Next(order[i].Locales.Count)]);
            return dealt;
        }

        /// <summary>The headless deal: written order, each run sector with its first locale.</summary>
        public IReadOnlyList<DealtSector> InOrder()
        {
            Check();
            return sectors.Select((sector, position) => Visit(sector, position, sector.Locales[0])).ToArray();
        }

        /// <summary>A visit no deal makes: a preview's picks and fixtures, on any layout with any locale and pacing.</summary>
        internal static DealtSector Stage(Sector layout, int position, LocaleSky locale, PacingBlock pacing) =>
            new(Key, layout, position, locale, pacing);

        private static DealtSector Visit(RunSector sector, int position, LocaleSky locale) =>
            new(Key, sector.Layout, position, locale, sector.PacingAt(position).block);

        public void Check()
        {
            if (sectors.Length > MostSectors)
                throw new InvalidOperationException($"Run '{name}' lists {sectors.Length} run sectors; a run holds at most {MostSectors}.");
            var listed = new HashSet<RunSector>();
            var localeOwners = new Dictionary<LocaleSky, RunSector>();
            for (var i = 0; i < sectors.Length; i++)
            {
                var sector = sectors[i];
                if (!sector)
                    throw new InvalidOperationException($"Run '{name}' has an empty entry at {i + 1}.");
                if (!listed.Add(sector))
                    throw new InvalidOperationException($"Run '{name}' lists run sector '{sector.name}' twice.");
                try
                {
                    sector.Check();
                }
                catch (InvalidOperationException invalid)
                {
                    throw new InvalidOperationException($"Run '{name}': {invalid.Message}", invalid);
                }
                foreach (var locale in sector.Locales)
                {
                    if (localeOwners.TryGetValue(locale, out var owner))
                        throw new InvalidOperationException(
                            $"Run '{name}' deals locale '{locale.name}' to both '{owner.name}' and '{sector.name}'; " +
                            "a locale belongs to one run sector.");
                    localeOwners.Add(locale, sector);
                }
            }
            foreach (var sector in sectors)
                for (var position = 0; position < sectors.Length; position++)
                {
                    try
                    {
                        _ = Visit(sector, position, sector.Locales[0]);
                    }
                    catch (InvalidOperationException invalid)
                    {
                        throw new InvalidOperationException(
                            $"Run '{name}': '{sector.name}' at position {position + 1}: {invalid.Message}", invalid);
                    }
                }
        }

        private void OnValidate() => Check();

        /// <summary>
        /// What a <see cref="DealtSector"/> constructor demands. Its constructor is private and its one instance sits
        /// in a private field of <see cref="SectorRun"/>, so only a deal or a visit staged here constructs one.
        /// </summary>
        public sealed class DealKey
        {
            private DealKey() { }

            // Only a type nested in SectorRun can write SectorRun's private field.
            internal static void Issue() => dealKey ??= new DealKey();
        }

#if UNITY_EDITOR
        internal const string SectorsField = nameof(sectors);
#endif
    }
}
