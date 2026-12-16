using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Elements.Stations.Visual;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class StationsTarget : TuningTarget
    {
        public override string Name => "Stations";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => game.sessionProfile.run.Sectors
            .SelectMany(sector => sector.GetComponentsInChildren<StationMotion>(true))
            .Select(motion => Linked<ScriptableObject>(motion, "feel"))
            .Distinct();
    }
}
