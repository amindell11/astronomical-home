using System;
using Asteroids.Fields;
using Balance;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using UnityEngine;

namespace Substrate.Sessions
{
    [Serializable]
    public sealed class PacingBlock
    {
        [Tooltip("How strong the elite the sector ends at is; it flies the sector's faction under that faction's elite name. " +
                 "None for a layout whose spine summons no elite.")]
        public EliteProfile elite;

        [Tooltip("The wave director's sector phases, in run order: each one's waves and timing.")]
        [Stat(Ordered = true)] public SectorPhase[] phases = Array.Empty<SectorPhase>();

        [Tooltip("Most rivals alive that this sector's waves fill to. A wave comes only while there is room for its rival; with none, it is dropped, minions too.")]
        [Stat, Min(1)] public int rivalCap = 1;

        [Tooltip("Most minions alive, hunt patrols included, that this sector's waves fill to. A wave's minions arrive trimmed to the room left.")]
        [Stat, Min(0)] public int minionCap = 4;

        [Tooltip("Patrols the sector's opening hunt spawns.")]
        [Stat, Min(0)] public int patrols;

        [Tooltip("Seconds the hunt lasts with no patrol calling the player in; then the alarm sounds anyway.")]
        [Stat, Min(0f)] public float searchSeconds;

        [Tooltip("Repair stations the sector places, each with its own supply.")]
        [Stat, Min(0)] public int repairStations;

        [Tooltip("Mod stations the sector places, each claimed once for one lull pick.")]
        [Stat, Min(0)] public int modStations;

        [Tooltip("Armories the sector places; each opens the weapon pick.")]
        [Stat, Min(0)] public int armories;

        [Tooltip("Asteroid field preset, for a layout whose field names none of its own.")]
        public AsteroidFieldSettings field;

        [Tooltip("Run the sector as the guided opening on every run, tutorial prompts on or off: one mod station " +
                 "straight ahead of the start, no search clock, and the waves held until the first mod pick closes, " +
                 "so a player who never docks never starts them. Pair it with zero patrols. Meant for the run's " +
                 "first position only.")]
        public bool openingLayout;
    }
}
