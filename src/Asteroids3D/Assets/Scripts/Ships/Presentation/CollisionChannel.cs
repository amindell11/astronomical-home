using System;

namespace Ships.Presentation
{
    /// <summary>
    /// Physical ship impacts reported to presentation consumers (collision audio, sparks).
    /// </summary>
    public sealed class CollisionChannel
    {
        public event Action<ShipCollision> Occurred;

        public void Raise(in ShipCollision collision) => Occurred?.Invoke(collision);
    }
}
