using System.Collections.Generic;
using Ships.Visuals.Breakup;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class ShipDeathTarget : TuningTarget
    {
        public override string Name => "Ship death";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[]
        {
            PreviewEntry.EnemyDeath, PreviewEntry.RunRecap, PreviewEntry.Combat
        };
        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            new ScriptableObject[] { SharedByShips<ShipBreakupVisual, DeathFeelProfile>(game, "feel"), game.recapFeel };
    }
}
