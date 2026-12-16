using System.Collections;
using System.Linq;
using Ships;
using Ships.Command;
using Ships.Presentation;
using Substrate;
using Substrate.Sectors.Factions;

namespace Game.Preview.Flight
{
    /// <summary>
    /// The RCS jets. Staging puts the player in the quiet fixture as Damage does, then spawns the picked
    /// hangar ship ahead of it, flown by a <see cref="ScriptedPilot"/> through a loop of strafes, hard
    /// rolls, turns and reverse, so every jet fires from the ship's own applied thrust. The camera holds
    /// on the flown ship, close up or at the game's zoom, and a faction pick dresses its flame the way a
    /// faction ship's is.
    /// </summary>
    public sealed class RcsJetsSubject : StagedSubject
    {
        private const float CloseUpSize = 3f;
        private const float Distance = 40f;

        private static readonly (float until, FlightInput command)[] Loop =
        {
            (0.6f, default),
            (2.1f, new FlightInput { strafe = 1f }),
            (2.6f, default),
            (4.1f, new FlightInput { strafe = -1f }),
            (4.6f, default),
            (5.1f, new FlightInput { strafe = 1f }),
            (5.6f, new FlightInput { strafe = -1f }),
            (6.1f, new FlightInput { strafe = 1f }),
            (6.6f, new FlightInput { strafe = -1f }),
            (7.1f, new FlightInput { strafe = 1f }),
            (7.6f, new FlightInput { strafe = -1f }),
            (8.1f, default),
            (9.3f, new FlightInput { yawTorque = 1f }),
            (9.6f, default),
            (10.8f, new FlightInput { yawTorque = -1f }),
            (11.3f, default),
            (12.5f, new FlightInput { thrust = -1f }),
            (13.5f, default),
        };

        private readonly Ship[] ships;
        private readonly Faction livery;
        private readonly bool closeUp;
        private Ship flown;
        private ScriptedPilot pilot;

        public RcsJetsSubject(Ship[] ships, int sector, int fixture, Faction livery, bool closeUp)
            : base(new PreviewSpan("RCS jets", Loop[^1].until, false), sector, ships.Select(ship => ship.name).ToArray(), fixture)
        {
            this.ships = ships;
            this.livery = livery;
            this.closeUp = closeUp;
        }

        private static FlightInput CommandAt(float seconds)
        {
            foreach (var (until, command) in Loop)
                if (seconds < until)
                    return command;
            return default;
        }

        protected override IEnumerator Stage()
        {
            if (World.LoadedSector != Sector) yield return World.Load(Sector);
            else World.RespawnPlayer();
            var player = World.Rig.Player.transform;
            var heading = GamePlane.WorldDirOnPlane(player.up);
            flown = StagedMoments.Fly(World.Session.Units, ships[Fixture], 0,
                GamePlane.WorldPointOnPlane(player.position + heading * Distance), GamePlane.PlanePose(GamePlane.Normal, heading));
            pilot = (ScriptedPilot)flown.Flight;
            // The flown ship's visual rig binds in Start, before it can wear a livery.
            yield return null;
            if (livery) flown.VisualRig.Wear(new ShipLivery(null, livery.flame, livery.shieldRing));
            World.Watch(flown);
            World.Observer.SetManualZoom(closeUp ? CloseUpSize : (float?)null);
        }

        public override void Show(int span, float seconds, float holdSeconds) => pilot.Command = CommandAt(seconds);

        public override void Dispose()
        {
            World.Observer.SetManualZoom(null);
            World.Watch(World.Rig.Player);
            World.Session.Units.DespawnShip(flown);
        }
    }
}
