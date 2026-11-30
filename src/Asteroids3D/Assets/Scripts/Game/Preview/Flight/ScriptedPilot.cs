using Ships.Command;
using UnityEngine;

namespace Game.Preview.Flight
{
    /// <summary>A preview ship's flight: drives whatever flight input it holds, every physics step.</summary>
    public sealed class ScriptedPilot : Ships.Command.Flight
    {
        private IThrusters thrusters;

        public FlightInput Command { get; set; }

        public override void Initialize(in ShipControl control) => thrusters = control.Thrusters;

        public override void ResetState() => Command = default;

        private void FixedUpdate() => thrusters.Drive(Command);
    }
}
