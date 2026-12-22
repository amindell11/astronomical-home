using System.Collections;
using System.Linq;
using Game.Player;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Substrate;
using UnityEngine;

namespace Game.Preview.Flight
{
    internal sealed class BulwarkRamSubject : StagedSubject
    {
        private readonly Ship bulwark;
        private readonly Ship vanguard;
        private readonly RamImpactFeel feel;
        private readonly ClockStops clock = new();
        private Ship rammer;
        private Ship target;
        private ScriptedPilot pilot;
        private RamHitStop hitStop;

        internal BulwarkRamSubject(Ship[] ships, RamImpactFeel feel, int sector)
            : base(new PreviewSpan("Bulwark ram", 3f, false), sector)
        {
            bulwark = ships.Single(ship => ship.KeystonePrefab as RamDash);
            vanguard = ships.Single(ship => ship.name == "Vanguard");
            this.feel = feel;
        }

        internal bool ClockStopped => clock.Stopped;

        protected override IEnumerator Stage()
        {
            if (World.LoadedSector != Sector) yield return World.Load(Sector);

            var origin = World.Rig.Player.transform.position + GamePlane.Right * 40f;
            var heading = GamePlane.PlaneDirToWorld(new Vector2(.88f, .48f).normalized);
            rammer = StagedMoments.Fly(World.Session.Units, bulwark, 0, origin, GamePlane.PlanePose(GamePlane.Normal, heading));
            target = StagedMoments.Fly(World.Session.Units, vanguard, 1, origin + heading * 5.4f,
                GamePlane.PlanePose(GamePlane.Normal, -heading));
            pilot = (ScriptedPilot)rammer.Flight;
            World.Watch(rammer);
            World.Observer.SetManualZoom(9f);
            hitStop = new RamHitStop((RamDash)rammer.Keystone, World.Observer, clock, feel);
        }

        public override void Show(int span, float seconds, float holdSeconds) =>
            pilot.Command = new FlightInput { keystone = seconds >= .65f && rammer.Keystone.Activations == 0 ? 1f : 0f };

        public override void Dispose()
        {
            hitStop.Dispose();
            World.Observer.SetManualZoom(null);
            World.Watch(World.Rig.Player);
            World.Session.Units.DespawnShip(target);
            World.Session.Units.DespawnShip(rammer);
        }
    }
}
