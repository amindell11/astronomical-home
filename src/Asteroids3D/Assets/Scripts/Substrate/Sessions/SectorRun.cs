using System;
using System.Collections.Generic;
using System.Linq;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sessions
{
    [CreateAssetMenu(fileName = "SectorRun", menuName = "Game/Sector Run")]
    public sealed class SectorRun : ScriptableObject
    {
        private const int MostSectors = 3;

        [Tooltip("The run sectors a run deals, at most three. A presented run shuffles them into positions and draws " +
                 "each one's sky; a headless run flies them in this order with each one's first sky.")]
        [SerializeField] private RunSector[] sectors = Array.Empty<RunSector>();

        public IReadOnlyList<RunSector> Sectors => sectors;

        public static SectorRun Create(params RunSector[] sectors)
        {
            var run = CreateInstance<SectorRun>();
            run.sectors = sectors ?? throw new ArgumentNullException(nameof(sectors));
            return run;
        }

        /// <summary>
        /// The run sectors shuffled into positions, each with a sky drawn from its own list. A non-empty
        /// <paramref name="firstFactionId"/> puts the sector flying that faction first.
        /// </summary>
        public IReadOnlyList<DealtSector> Deal(System.Random random, string firstFactionId = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var order = sectors.ToArray();
            for (var i = order.Length - 1; i > 0; i--)
            {
                var pick = random.Next(i + 1);
                (order[i], order[pick]) = (order[pick], order[i]);
            }
            if (!string.IsNullOrEmpty(firstFactionId))
            {
                var index = Array.FindIndex(order,
                    sector => string.Equals(sector.Faction.id, firstFactionId, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                    throw new ArgumentException(
                        $"No run sector in '{name}' flies faction '{firstFactionId}'. This run has: " +
                        $"{string.Join(", ", sectors.Select(sector => sector.Faction.id))}.", nameof(firstFactionId));
                (order[index], order[0]) = (order[0], order[index]);
            }
            var dealt = new DealtSector[order.Length];
            for (var i = 0; i < order.Length; i++)
                dealt[i] = new DealtSector(order[i], i, order[i].Skies[random.Next(order[i].Skies.Count)]);
            return dealt;
        }

        /// <summary>The run sectors in written order, each with its first sky: the headless deal.</summary>
        public IReadOnlyList<DealtSector> InOrder() =>
            sectors.Select((sector, position) => new DealtSector(sector, position, sector.Skies[0])).ToArray();

        /// <summary>
        /// <paramref name="source"/> landing at <paramref name="position"/> of the deal being flown, with its first sky and
        /// the pacing of <paramref name="pacingTier"/>; throws when it is not in this run.
        /// </summary>
        internal DealtSector DealtAt(RunSector source, int pacingTier, int position)
        {
            if (!sectors.Contains(source))
                throw new ArgumentException($"Run '{name}' does not hold run sector '{(source ? source.name : "none")}'.",
                    nameof(source));
            source.Check();
            return new DealtSector(source, position, source.Skies[0], pacingTier);
        }

        public void Check()
        {
            if (sectors.Length > MostSectors)
                throw new InvalidOperationException($"Run '{name}' lists {sectors.Length} run sectors; a run holds at most {MostSectors}.");
            var listed = new HashSet<RunSector>();
            var skyOwners = new Dictionary<LocaleSky, RunSector>();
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
                foreach (var sky in sector.Skies)
                {
                    if (skyOwners.TryGetValue(sky, out var owner))
                        throw new InvalidOperationException(
                            $"Run '{name}' deals sky '{sky.name}' to both '{owner.name}' and '{sector.name}'; " +
                            "a sky belongs to one run sector.");
                    skyOwners.Add(sky, sector);
                }
            }
            foreach (var sector in sectors)
                for (var position = 0; position < sectors.Length; position++)
                {
                    try
                    {
                        _ = new DealtSector(sector, position, sector.Skies[0]);
                    }
                    catch (InvalidOperationException invalid)
                    {
                        throw new InvalidOperationException(
                            $"Run '{name}': '{sector.name}' at position {position + 1}: {invalid.Message}", invalid);
                    }
                }
        }

        private void OnValidate() => Check();

#if UNITY_EDITOR
        internal const string SectorsField = nameof(sectors);
#endif
    }
}
