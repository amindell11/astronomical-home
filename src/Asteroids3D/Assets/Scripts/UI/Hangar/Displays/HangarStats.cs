using System;
using System.Collections.Generic;
using Ships;
using UnityEngine;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// The six ship stats the ship screen shows as ranks, read off ship prefab assets where Awake
    /// never ran.
    /// </summary>
    public static class HangarStats
    {
        public const int Count = 6;
        public const int Ranks = 5;

        public static float Value(Ship ship, HangarStat stat) => stat switch
        {
            HangarStat.Hull => ship.maxHealth,
            HangarStat.Shield => ship.Shield ? ship.Shield.maxShield : 0f,
            HangarStat.Regen => ship.Shield ? ship.Shield.shieldRegenRate : 0f,
            HangarStat.Speed => ship.Engine.maxSpeed,
            HangarStat.Accel => ship.Engine.forwardForce / ship.mass,
            HangarStat.Turn => ship.Engine.maxYawRate,
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, null)
        };

        // 1 for the offer's weakest ship on this stat, 5 for its strongest, in even steps between.
        public static int Rank(Ship ship, IReadOnlyList<Ship> ships, HangarStat stat)
        {
            var min = Value(ships[0], stat);
            var max = min;
            for (var i = 1; i < ships.Count; i++)
            {
                var sample = Value(ships[i], stat);
                if (sample < min) min = sample;
                if (sample > max) max = sample;
            }

            if (max - min < 1e-4f) return Ranks;
            var span = (Value(ship, stat) - min) / (max - min);
            return Mathf.Clamp(1 + Mathf.RoundToInt((Ranks - 1) * span), 1, Ranks);
        }
    }
}
