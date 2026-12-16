using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Elements;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class AsteroidsTarget : TuningTarget
    {
        public override string Name => "Asteroids";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => game.sessionProfile.run.Sectors
            .SelectMany(sector => sector.Spawners.OfType<AsteroidFieldSpawner>())
            .Select(spawner => Linked<ScriptableObject>(spawner, "preset"))
            .Where(preset => preset)
            .Distinct();
    }
}
