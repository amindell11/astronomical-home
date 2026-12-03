using System;
using System.Collections.Generic;
using Balance;
using Substrate.Sectors;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sessions
{
    /// <summary>
    /// Marks a sector prefab as one a run deals: the locales it may show and the pacing asset it flies at each
    /// run position. The place itself, its faction and look included, lives on the prefab's own parts.
    /// <see cref="SectorRun.Deal"/> turns it into a <see cref="DealtSector"/> for one position and one locale,
    /// and a session hands its sector modules only that dealt copy. Nothing yet stops other code in this
    /// assembly from reading this component.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1681
    /// </summary>
    [RequireComponent(typeof(Sector))]
    [DisallowMultipleComponent]
    public sealed class RunSector : MonoBehaviour
    {
        [Tooltip("The skies this sector may show; a presented run draws one each time it deals the sector. " +
                 "No two run sectors in one run may list the same sky.")]
        [SerializeField] private LocaleSky[] locales = Array.Empty<LocaleSky>();

        [Tooltip("The pacing this sector flies when dealt first in a run: waves, caps, hunt, stations, elite and field preset.")]
        [Stat, SerializeField] private SectorPacing first;

        [Tooltip("The pacing this sector flies when dealt second in a run.")]
        [Stat, SerializeField] private SectorPacing second;

        [Tooltip("The pacing this sector flies when dealt third in a run.")]
        [Stat, SerializeField] private SectorPacing third;

        public Sector Layout => GetComponent<Sector>();
        public IReadOnlyList<LocaleSky> Locales => locales;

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
            if (!Layout.Faction)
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

        private void OnValidate() => Check();

#if UNITY_EDITOR
        internal const string LocalesField = nameof(locales);
        internal static readonly string[] PacingFields = { nameof(first), nameof(second), nameof(third) };

        /// <summary>Test seam: replaces the authored locales and pacing without validating them, so a test can author a bad one.</summary>
        internal void Set(LocaleSky[] locales, SectorPacing first, SectorPacing second, SectorPacing third)
        {
            this.locales = locales;
            this.first = first;
            this.second = second;
            this.third = third;
        }
#endif
    }
}
