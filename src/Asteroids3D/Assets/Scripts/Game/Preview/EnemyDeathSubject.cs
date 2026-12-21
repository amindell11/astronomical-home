using System.Collections;
using System.Linq;
using Ships;
using Substrate;

namespace Game.Preview
{
    /// <summary>
    /// One enemy's death. Staging puts the player in the quiet fixture as Damage does, then spawns the
    /// picked hangar ship pilotless on the enemy team, ahead of the player and facing it. Half a second
    /// in, the victim dies through <see cref="StagedMoments.Kill"/>, so the breakup is the ship's own.
    /// </summary>
    public sealed class EnemyDeathSubject : StagedSubject
    {
        private const float Distance = 20f;
        private const float KillSeconds = .5f;
        private readonly Ship[] ships;
        private Ship victim;
        private bool killed;

        public EnemyDeathSubject(Ship[] ships, int sector, int fixture) : base(new PreviewSpan("Enemy death", 4f, false),
            sector, ships.Select(ship => ship.name).ToArray(), fixture) => this.ships = ships;

        protected override IEnumerator Stage()
        {
            if (World.LoadedSector != Sector) yield return World.Load(Sector);
            else World.RespawnPlayer();
            var player = World.Rig.Player.transform;
            var heading = GamePlane.WorldDirOnPlane(player.up);
            victim = World.Session.Units.SpawnShip(ships[Fixture], null, 1,
                GamePlane.WorldPointOnPlane(player.position + heading * Distance),
                GamePlane.PlanePose(GamePlane.Normal, -heading), null);
            // The victim's visual rig binds in Start, before any kill can land.
            yield return null;
        }

        public override void Show(int span, float seconds, float holdSeconds)
        {
            if (killed || seconds < KillSeconds) return;
            killed = true;
            StagedMoments.Kill(victim);
        }

        public override void Dispose() => World.Session.Units.DespawnShip(victim);
    }
}
