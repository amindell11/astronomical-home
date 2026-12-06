using System;
using Balance;
using UnityEngine;

namespace Substrate.Sectors.Factions
{
    [Serializable]
    public struct WaveRecipe
    {
        [Tooltip("The recipe name used to identify this wave in authoring.")]
        public string name;
        [Tooltip("The leading rival's kit and arrival role.")]
        [Stat] public WaveEntry rival;
        [Tooltip("Minion kits and arrival roles in priority order. Smaller waves take the first entries; larger waves fill with baseline minions.")]
        [Stat(Ordered = true)] public WaveEntry[] minions;

        public WaveRecipe(string name, WaveEntry rival, WaveEntry[] minions)
        {
            this.name = name;
            this.rival = rival;
            this.minions = minions;
        }
    }
}
