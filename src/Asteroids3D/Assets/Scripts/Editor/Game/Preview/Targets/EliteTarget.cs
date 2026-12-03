using System;
using System.Collections.Generic;
using System.Linq;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class EliteTarget : TuningTarget
    {
        private readonly string name;
        private readonly string fixture;

        public EliteTarget(string name, PreviewEntry entry, string fixture)
        {
            this.name = name;
            this.fixture = fixture;
            Entries = new[] { entry };
        }

        public override string Name => name;
        public override IReadOnlyList<PreviewEntry> Entries { get; }
        public override IEnumerable<ScriptableObject> Profiles(GameHost game) => new ScriptableObject[] { Profile() };

        // Read through serialization, so the wave director grows no member for the preview.
        private EliteProfile Profile()
        {
            var director = PreviewHostBootstrap.FixtureSector(fixture).Layout.Spawners.OfType<WaveDirector>().SingleOrDefault();
            EliteProfile profile = null;
            if (director)
            {
                using var serialized = new SerializedObject(director);
                profile = serialized.FindProperty("eliteProfile").objectReferenceValue as EliteProfile;
            }
            if (!profile)
                throw new InvalidOperationException($"The {fixture} fixture's wave director must name an elite.");
            return profile;
        }
    }
}
