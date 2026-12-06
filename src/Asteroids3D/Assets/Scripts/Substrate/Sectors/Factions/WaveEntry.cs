using System;
using Balance;
using Combat.Weapons;
using UnityEngine;

namespace Substrate.Sectors.Factions
{
    [Serializable]
    public struct WaveEntry
    {
        [Tooltip("The kit this ship carries, replacing its baseline kit.")]
        [Stat] public WeaponComponent kit;
        [Tooltip("Where this ship arrives relative to the wave bearing; only rivals may ambush ahead.")]
        [Stat] public ArrivalRole role;

        public WaveEntry(WeaponComponent kit, ArrivalRole role)
        {
            this.kit = kit;
            this.role = role;
        }
    }
}
