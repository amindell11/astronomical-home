using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Player;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Substrate;
using UnityEngine;

namespace Game.Preview.Flight
{
    internal sealed class BulwarkRamSubject : IPreviewSubject
    {
        private static readonly PreviewSpan Timeline = new("Bulwark ram", 3f, false);
        private readonly Ship bulwark;
        private readonly Ship vanguard;
        private readonly RamImpactFeel feel;
        private readonly int sector;
        private readonly ClockStops clock = new();
        private PreviewWorld world;
        private Ship rammer;
        private Ship target;
        private ScriptedPilot pilot;
        private RamHitStop hitStop;

        internal BulwarkRamSubject(Ship[] ships, RamImpactFeel feel, int sector)
        {
            bulwark = ships.Single(ship => ship.KeystonePrefab as RamDash);
            vanguard = ships.Single(ship => ship.name == "Vanguard");
            this.feel = feel;
            this.sector = sector;
        }

        internal bool ClockStopped => clock.Stopped;
        public string Name => Timeline.Name;
        public bool Scrubs => false;
        public IReadOnlyList<string> Fixtures => Array.Empty<string>();
        public int Fixture => 0;
        public int SpanCount => 1;
        public void SelectFixture(int index)
        {
            if (index != 0) throw new ArgumentOutOfRangeException(nameof(index));
        }

        public PreviewSpan Span(int index) => index == 0 ? Timeline : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator Compose(PreviewWorld world)
        {
            this.world = world;
            if (world.LoadedSector != sector)
                yield return StagedMoments.ReloadSector(world.Session, world.Rig, world.Sectors[sector]);
            world.LoadedSector = sector;

            var origin = world.Rig.Player.transform.position + GamePlane.Right * 40f;
            var heading = GamePlane.PlaneDirToWorld(new Vector2(.88f, .48f).normalized);
            rammer = StagedMoments.Fly(world.Session.Units, bulwark, 0, origin, GamePlane.PlanePose(GamePlane.Normal, heading));
            target = StagedMoments.Fly(world.Session.Units, vanguard, 1, origin + heading * 5.4f,
                GamePlane.PlanePose(GamePlane.Normal, -heading));
            pilot = (ScriptedPilot)rammer.Flight;
            Watch(rammer);
            world.Observer.SetManualZoom(9f);
            hitStop = new RamHitStop((RamDash)rammer.Keystone, world.Observer, clock, feel);
        }

        public void Show(int span, float seconds, float holdSeconds) =>
            pilot.Command = new FlightInput { keystone = seconds >= .65f && rammer.Keystone.Activations == 0 ? 1f : 0f };

        private void Watch(Ship ship)
        {
            world.Observer.SetSubject(ship.transform, ship.Rigidbody, newHull: ship, newDamage: ship.Damage, newShake: ship.Shake);
            world.Observer.ResumeFollow();
        }

        public void Dispose()
        {
            hitStop.Dispose();
            world.Observer.SetManualZoom(null);
            Watch(world.Rig.Player);
            world.Session.Units.DespawnShip(target);
            world.Session.Units.DespawnShip(rammer);
        }
    }
}
