using System.Collections.Generic;
using System.Linq;
using AI.Tactics;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class TacticsTarget : TuningTarget
    {
        public override string Name => "Tactics";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.CrowdedFight };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new[] { "Aggressor", "Orbiter", "Kiter", "Lurker", "Elite", "Escort" }
                .Select(kind => AiSettings<Temper>($"Tactics/{kind}Temper"));
    }
}
