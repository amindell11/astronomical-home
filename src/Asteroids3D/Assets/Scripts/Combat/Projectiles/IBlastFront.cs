using System;

namespace Combat.Projectiles
{
    public interface IBlastFront : IReleasable
    {
        float Radius { get; }
        float MaxRadius { get; }
        bool Pulls { get; }
        event Action Begun;
    }
}
