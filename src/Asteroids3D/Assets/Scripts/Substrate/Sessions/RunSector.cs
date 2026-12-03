using System;
using System.Collections.Generic;
using Asteroids.Spawning;
using Balance;
using Objectives;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sessions
{
    /// <summary>
    /// The authored source a run deals from: a sector prefab's faction, the locales it may show, its world
    /// look, and the pacing asset it flies at each run position. <see cref="SectorRun.Deal"/> turns it into
    /// a <see cref="DealtSector"/> for one position and one locale, and a session hands its sector modules
    /// only that dealt copy. Nothing yet stops other code in this assembly from reading this component.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1681
    /// </summary>
    [RequireComponent(typeof(Sector))]
    [DisallowMultipleComponent]
    public sealed class RunSector : MonoBehaviour
    {
        [Tooltip("The sector layout this run sector deals: the Sector on this same prefab. Filled in when the component is added.")]
        [SerializeField] private Sector layout;

        [Tooltip("The side this sector's enemies belong to: its waves, hunt and elite fly that faction's ships, " +
                 "wherever in the run the sector lands.")]
        [Stat, SerializeField] private Faction faction;

        [Tooltip("The skies this sector may show; a presented run draws one each time it deals the sector. " +
                 "No two run sectors in one run may list the same sky.")]
        [SerializeField] private LocaleSky[] locales = Array.Empty<LocaleSky>();

        [Tooltip("The rocks this sector spawns, and the rocks they break into: their meshes, prefab, size, speed and spin ranges. " +
                 "Unset → the field's own stock rocks.")]
        [SerializeField] private AsteroidSpawnSettings rocks;

        [Tooltip("Background rocks and wrecks drawn below the flight plane in this sector, seeded by its asteroid field. " +
                 "Unset → no scenery. Visual only: never an obstacle or target.")]
        [SerializeField] private SectorScenery scenery;

        [Tooltip("How the find stations in this sector are dressed: a dressed model for each kind and the palettes they roll.")]
        [SerializeField] private StationDress stationDress;

        [Tooltip("Optional jump gate placed at its prefab pose under the sector on arrival. " +
                 "It arms in place and launches along local +Y. Empty uses the sector's usual extraction zone.")]
        [SerializeField] private FixedJumpGate jumpGate;

        [Tooltip("The pacing this sector flies when dealt first in a run: waves, caps, hunt, stations, elite and field preset.")]
        [Stat, SerializeField] private SectorPacing first;

        [Tooltip("The pacing this sector flies when dealt second in a run.")]
        [Stat, SerializeField] private SectorPacing second;

        [Tooltip("The pacing this sector flies when dealt third in a run.")]
        [Stat, SerializeField] private SectorPacing third;

        public Sector Layout => layout;
        public Faction Faction => faction;
        public IReadOnlyList<LocaleSky> Locales => locales;
        public AsteroidSpawnSettings Rocks => rocks;
        public SectorScenery Scenery => scenery;
        public StationDress StationDress => stationDress;
        public FixedJumpGate JumpGate => jumpGate;

        public SectorPacing PacingAt(int position) => position switch
        {
            0 => first,
            1 => second,
            2 => third,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position,
                $"Run sector '{name}' has pacing for positions 0 to 2 only.")
        };

        public void Check()
        {
            if (!layout)
                throw new InvalidOperationException($"Run sector '{name}' has no layout.");
            if (layout.gameObject != gameObject)
                throw new InvalidOperationException(
                    $"Run sector '{name}' deals layout '{layout.name}', which is not the Sector on its own prefab.");
            if (!faction)
                throw new InvalidOperationException($"Run sector '{name}' has no faction.");
            if (locales.Length == 0)
                throw new InvalidOperationException($"Run sector '{name}' lists no locales.");
            var listed = new HashSet<LocaleSky>();
            foreach (var locale in locales)
            {
                if (!locale)
                    throw new InvalidOperationException($"Run sector '{name}' has an empty locale entry.");
                if (!listed.Add(locale))
                    throw new InvalidOperationException($"Run sector '{name}' lists locale '{locale.name}' twice.");
            }
            for (var position = 0; position < 3; position++)
            {
                var pacing = PacingAt(position);
                if (!pacing)
                    throw new InvalidOperationException($"Run sector '{name}' has no pacing for position {position + 1}.");
                if (pacing.block == null)
                    throw new InvalidOperationException(
                        $"Run sector '{name}' flies pacing '{pacing.name}' at position {position + 1}, which holds no pacing block.");
            }
        }

        private void Reset() => layout = GetComponent<Sector>();

        private void OnValidate() => Check();

#if UNITY_EDITOR
        internal const string FactionField = nameof(faction);
        internal const string LocalesField = nameof(locales);
        internal const string RocksField = nameof(rocks);
        internal const string SceneryField = nameof(scenery);
        internal const string StationDressField = nameof(stationDress);
        internal const string JumpGateField = nameof(jumpGate);
        internal static readonly string[] PacingFields = { nameof(first), nameof(second), nameof(third) };

        /// <summary>Test seam: replaces the authored identity without validating it, so a test can author a bad one.</summary>
        internal void Set(Sector layout, Faction faction, LocaleSky[] locales, SectorPacing first, SectorPacing second,
            SectorPacing third)
        {
            this.layout = layout;
            this.faction = faction;
            this.locales = locales;
            this.first = first;
            this.second = second;
            this.third = third;
        }

        /// <summary>Test seam: takes <paramref name="from"/>'s rocks, scenery, station dress and jump gate.</summary>
        internal void CopyLook(RunSector from)
        {
            rocks = from.rocks;
            scenery = from.scenery;
            stationDress = from.stationDress;
            jumpGate = from.jumpGate;
        }
#endif
    }
}
