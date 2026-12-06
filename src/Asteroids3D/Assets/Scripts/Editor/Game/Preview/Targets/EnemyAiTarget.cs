using System;
using System.Collections.Generic;
using System.Linq;
using AI.Gunnery;
using AI.Jobs.Search;
using AI.Navigation.MPC;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class EnemyAiTarget : TuningTarget
    {
        public override string Name => "Enemy AI";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.CrowdedFight, PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new[] { "Bastion", "Shoal", "Veil", "AgentPilot" }.Select(pilot => Settings<MpcSettings>($"MPC/MpcSettings_{pilot}"))
                .Concat(new[] { "EnemyPilot", "Minion" }.Select(pilot => Settings<AimSettings>($"Aim/AimSettings_{pilot}")))
                .Concat(new[] { Settings<SearchSettings>("SearchSettings") });

        private static ScriptableObject Settings<T>(string name) where T : ScriptableObject
        {
            var path = $"Assets/Settings/AI/{name}.asset";
            var settings = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!settings) throw new InvalidOperationException($"The enemy AI settings '{path}' are missing.");
            return settings;
        }
    }
}
