using System;
using Damage;
using Ships.Registry;

namespace Ships.Damage
{
    /// <summary>The damage surface presentation binds to; a flight polls <see cref="Ships.Command.IShipStatus"/> instead.</summary>
    public interface IDamageEvents
    {
        event Action<AppliedDamage> OnDamaged;

        /// <summary>Victim id and the killing blow. Fires once per life.</summary>
        event Action<ShipId, DamageInfo> OnDeath;

        Resource Health { get; }
        RegenResource Shield { get; }
    }
}
