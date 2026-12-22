using System;
using System.Collections;

namespace Game.Preview
{
    /// <summary>
    /// One HUD moment. Startup starts a run as the game does, Extraction reloads a fixture whose spine
    /// opens extraction on the player, and Damage and Low hull play in a quiet fixture, respawning the
    /// player fresh when that fixture is already loaded. Their hit lands on the first frame the
    /// transport moves, so a restart re-composes the same moment.
    /// </summary>
    public sealed class HudReplaySubject : StagedSubject
    {
        private readonly PreviewEntry moment;
        private bool triggered;

        public HudReplaySubject(PreviewEntry moment, int sector) : base(moment switch
        {
            PreviewEntry.Startup => new PreviewSpan("Startup", 8f, false),
            PreviewEntry.LowHull => new PreviewSpan("Low hull", 10f, false),
            PreviewEntry.Damage => new PreviewSpan("Damage", 2.5f, false),
            PreviewEntry.Extraction => new PreviewSpan("Extraction", 5f, false),
            _ => throw new ArgumentOutOfRangeException(nameof(moment), moment, "Not a HUD moment.")
        }, sector) => this.moment = moment;

        protected override IEnumerator Stage()
        {
            if (moment == PreviewEntry.Startup)
            {
                yield return StagedMoments.StartRun(World.Session, World.Rig, World.Sectors[Sector]);
                World.LoadedSector = Sector;
            }
            else if (moment == PreviewEntry.Extraction || World.LoadedSector != Sector)
                yield return World.Load(Sector);
            else
                World.RespawnPlayer();
        }

        public override void Show(int span, float seconds, float holdSeconds)
        {
            if (triggered || seconds <= 0f) return;
            triggered = true;
            var player = World.Rig.Player;
            if (moment == PreviewEntry.Damage)
                StagedMoments.Hit(player, player.Damage.Shield.CurrentValue + .25f * player.Damage.Health.MaxValue);
            else if (moment == PreviewEntry.LowHull)
                StagedMoments.BringHullTo(player, .2f);
        }

        public override void Dispose()
        {
            if (moment == PreviewEntry.Startup) World.Rig.EnterSector(null);
        }
    }
}
