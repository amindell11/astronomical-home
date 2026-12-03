using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class AsteroidsTarget : TuningTarget
    {
        public override string Name => "Asteroids";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game)
        {
            var sectors = game.sessionProfile.run.Sectors;
            return sectors
                .SelectMany(sector => Enumerable.Range(0, sectors.Count).Select(position => sector.PacingAt(position).block.field))
                .Distinct();
        }
    }
}
