using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ships;
using Ships.Command;
using Ships.Presentation;
using Substrate;
using Substrate.Sectors.Factions;

namespace Game.Preview.Flight
{
    /// <summary>
    /// The RCS jets as a preview subject that plays from its start. Composing stages the player in the
    /// quiet fixture as Damage does, then spawns the picked hangar ship ahead of it, flown by a
    /// <see cref="ScriptedPilot"/> through a loop of strafes, hard rolls, turns and reverse, so every
    /// jet fires from the ship's own applied thrust. The camera holds on the flown ship, close up or at
    /// the game's zoom, and a faction pick dresses its flame the way a faction ship's is.
    /// </summary>
    public sealed class RcsJetsSubject : IPreviewSubject
    {
        private const float CloseUpSize = 3f;
        private const float Distance = 40f;

        private static readonly (float until, PilotCommand command)[] Loop =
        {
            (0.6f, default),
            (2.1f, new PilotCommand { strafe = 1f }),
            (2.6f, default),
            (4.1f, new PilotCommand { strafe = -1f }),
            (4.6f, default),
            (5.1f, new PilotCommand { strafe = 1f }),
            (5.6f, new PilotCommand { strafe = -1f }),
            (6.1f, new PilotCommand { strafe = 1f }),
            (6.6f, new PilotCommand { strafe = -1f }),
            (7.1f, new PilotCommand { strafe = 1f }),
            (7.6f, new PilotCommand { strafe = -1f }),
            (8.1f, default),
            (9.3f, new PilotCommand { yawTorque = 1f }),
            (9.6f, default),
            (10.8f, new PilotCommand { yawTorque = -1f }),
            (11.3f, default),
            (12.5f, new PilotCommand { thrust = -1f }),
            (13.5f, default),
        };

        private static readonly PreviewSpan Timeline = new("RCS jets", Loop[^1].until, false);
        private readonly Ship[] ships;
        private readonly int sector;
        private readonly Faction livery;
        private readonly bool closeUp;
        private PreviewWorld world;
        private Ship flown;
        private ScriptedPilot pilot;

        public RcsJetsSubject(Ship[] ships, int sector, int fixture, Faction livery, bool closeUp)
        {
            this.ships = ships;
            this.sector = sector;
            this.livery = livery;
            this.closeUp = closeUp;
            Fixtures = ships.Select(ship => ship.name).ToArray();
            SelectFixture(fixture);
        }

        public string Name => Timeline.Name;
        public bool Scrubs => false;
        public IReadOnlyList<string> Fixtures { get; }
        public int Fixture { get; private set; }
        public int SpanCount => 1;

        public void SelectFixture(int index)
        {
            if (index < 0 || index >= ships.Length) throw new ArgumentOutOfRangeException(nameof(index));
            Fixture = index;
        }

        public PreviewSpan Span(int index) => index == 0 ? Timeline : throw new ArgumentOutOfRangeException(nameof(index));

        private static PilotCommand CommandAt(float seconds)
        {
            foreach (var (until, command) in Loop)
                if (seconds < until)
                    return command;
            return default;
        }

        public IEnumerator Compose(PreviewWorld world)
        {
            this.world = world;
            if (world.LoadedSector != sector)
                yield return StagedMoments.ReloadSector(world.Session, world.Rig, sector);
            else
                world.Session.Units.RespawnShip(world.Rig.Player.Id, world.Session.ActiveSector.StartPoint, 0f);
            world.LoadedSector = sector;
            var player = world.Rig.Player.transform;
            var heading = GamePlane.WorldDirOnPlane(player.up);
            flown = StagedMoments.Fly(world.Session.Units, ships[Fixture], 0,
                GamePlane.WorldPointOnPlane(player.position + heading * Distance), GamePlane.PlanePose(GamePlane.Normal, heading));
            pilot = (ScriptedPilot)flown.Commander;
            // The flown ship's visual rig binds in Start, before it can wear a livery.
            yield return null;
            if (livery) flown.VisualRig.Wear(new ShipLivery(null, livery.flame, livery.shieldRing));
            Watch(flown);
            world.Observer.SetManualZoom(closeUp ? CloseUpSize : (float?)null);
        }

        public void Show(int span, float seconds, float holdSeconds)
        {
            pilot.Command = CommandAt(seconds);
        }

        // As the player rig binds its ship, so the observer frames and zooms on it as in play.
        private void Watch(Ship ship)
        {
            world.Observer.SetSubject(ship.transform, ship.Rigidbody, newHull: ship, newDamage: ship.Damage, newShake: ship.Shake);
            world.Observer.ResumeFollow();
        }

        public void Dispose()
        {
            world.Observer.SetManualZoom(null);
            Watch(world.Rig.Player);
            world.Session.Units.DespawnShip(flown);
        }
    }
}
