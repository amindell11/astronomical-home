using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class HuntTarget : TuningTarget
    {
        public override string Name => "Hunt";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        // A sector may lack a hunt, a repair station or a beacon cache; each missing one gives no profile.
        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => game.sessionProfile.run.Sectors
            .SelectMany(sector => new Object[]
            {
                sector.GetComponentInChildren<SectorHunt>(true),
                sector.GetComponentInChildren<RepairStation>(true),
                sector.GetComponentInChildren<BeaconCache>(true)
            })
            .Where(owner => owner)
            .Select(owner => Linked<ScriptableObject>(owner, "feel"))
            .SelectMany(WithBonuses)
            .Distinct();

        // The cache's bonuses are mod assets, and their amounts are what the owner tunes.
        private static IEnumerable<ScriptableObject> WithBonuses(ScriptableObject feel)
        {
            var cache = feel as BeaconCacheFeelProfile;
            return cache ? cache.bonuses.Cast<ScriptableObject>().Prepend(feel) : new[] { feel };
        }
    }
}
