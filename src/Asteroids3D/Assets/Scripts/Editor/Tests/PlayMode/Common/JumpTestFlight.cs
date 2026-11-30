using Ships;
using Ships.Command;
using Utils;

namespace Tests.PlayMode.Common
{
    /// <summary>A non-player hero's flight: raises its ship's jump request on cue.</summary>
    public sealed class JumpTestFlight : Flight
    {
        private IJumpDrive jump;

        /// <summary>Factory test ships never run Ship.Initialize, so the jump drive is handed over here.</summary>
        public static JumpTestFlight Fly(Ship ship)
        {
            var flight = ship.gameObject.AddComponent<JumpTestFlight>();
            ship.AdoptFlight(flight);
            flight.Initialize(new ShipControl(ship, ship.Movement, new SeedScope(0), jump: ship));
            return flight;
        }

        public override void Initialize(in ShipControl control) => jump = control.Jump;

        public void RequestJump() => jump.RequestJump();
    }
}
