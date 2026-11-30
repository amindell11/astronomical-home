using Ships.Command;
using UnityEngine;

namespace Game.Preview.Flight
{
    /// <summary>A preview ship's commander: drives whatever pilot command it holds, every physics step.</summary>
    public sealed class ScriptedPilot : Commander
    {
        private IPilot pilot;

        public PilotCommand Command { get; set; }

        public override void Initialize(in ShipControl control) => pilot = control.Pilot;

        public override void ResetState() => Command = default;

        private void FixedUpdate() => pilot.Drive(Command);
    }
}
