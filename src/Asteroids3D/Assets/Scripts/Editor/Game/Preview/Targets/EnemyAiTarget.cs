using System.Collections.Generic;
using System.Linq;
using AI.Gunnery;
using AI.Jobs.Search;
using AI.Navigation.MPC;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class EnemyAiTarget : TuningTarget
    {
        public override string Name => "Enemy AI";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.CrowdedFight, PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new[] { "Bastion", "Shoal", "Veil", "AgentPilot" }
                .Select(pilot => (ScriptableObject)AiSettings<MpcSettings>($"MPC/MpcSettings_{pilot}"))
                .Concat(new[] { "EnemyPilot", "Minion" }.Select(pilot => AiSettings<AimSettings>($"Aim/AimSettings_{pilot}")))
                .Append(AiSettings<SearchSettings>("SearchSettings"));
    }
}
