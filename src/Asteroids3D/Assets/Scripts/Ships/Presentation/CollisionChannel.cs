using System;

namespace Ships.Presentation
{
    /// <summary>
    /// Ship-on-asteroid impacts reported to presentation consumers (collision audio, sparks).
    /// </summary>
    public sealed class CollisionChannel
    {
        public event Action<ShipCollision> Occurred;

        public void Raise(in ShipCollision collision) => Occurred?.Invoke(collision);
    }
}
