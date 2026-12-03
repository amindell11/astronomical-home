using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class AsteroidsTarget : TuningTarget
    {
        public override string Name => "Asteroids";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => game.sessionProfile.run.Sectors
            .SelectMany(sector => sector.Spawners.OfType<AsteroidFieldSpawner>())
            .Select(Preset)
            .Where(preset => preset)
            .Distinct();

        // Read through serialization, so the spawner grows no member for the preview.
        private static ScriptableObject Preset(AsteroidFieldSpawner spawner)
        {
            using var serialized = new SerializedObject(spawner);
            return (ScriptableObject)serialized.FindProperty("preset").objectReferenceValue;
        }
    }
}
