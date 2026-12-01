using System;
using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Balance;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using UnityEngine;

namespace Substrate.Sessions
{
    [CreateAssetMenu(fileName = "SectorRun", menuName = "Game/Sector Run")]
    public sealed class SectorRun : ScriptableObject
    {
        [Tooltip("The sectors to load, in order; the host decides when to move to the next.")]
        [SerializeField] private SectorEntry[] sectors = Array.Empty<SectorEntry>();

        [Tooltip("Locales the Random rows draw from at each run's start, never repeating within a run. " +
                 "Locales named rows use are left out.")]
        [SerializeField] private LocaleSky[] localePool = Array.Empty<LocaleSky>();

        public IReadOnlyList<SectorEntry> Sectors => sectors;

        public IReadOnlyList<LocaleSky> LocalePool => localePool;

        public static SectorRun Create(params SectorEntry[] rows) => Create(Array.Empty<LocaleSky>(), rows);

        public static SectorRun Create(LocaleSky[] pool, params SectorEntry[] rows)
        {
            var run = CreateInstance<SectorRun>();
            run.sectors = rows ?? throw new ArgumentNullException(nameof(rows));
            run.localePool = pool ?? throw new ArgumentNullException(nameof(pool));
            return run;
        }

        /// <summary>One locale per row: named rows keep theirs; Random rows draw from the pool without repeats.</summary>
        public LocaleSky[] DrawLocales(System.Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var drawable = DrawableLocales();
            var drawn = new LocaleSky[sectors.Length];
            for (var i = 0; i < sectors.Length; i++)
            {
                if (!sectors[i].random)
                {
                    drawn[i] = sectors[i].locale;
                    continue;
                }
                var pick = random.Next(drawable.Count);
                drawn[i] = drawable[pick];
                drawable.RemoveAt(pick);
            }
            return drawn;
        }

        /// <summary>The rows' factions in a fresh order; a row's pacing and elite stay with its place in the run.</summary>
        public Faction[] DealFactions(System.Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var dealt = sectors.Select(row => row.faction).ToArray();
            for (var i = dealt.Length - 1; i > 0; i--)
            {
                var pick = random.Next(i + 1);
                (dealt[i], dealt[pick]) = (dealt[pick], dealt[i]);
            }
            return dealt;
        }

        public static void PutFirst(Faction[] dealt, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var index = -1;
            for (var i = 0; i < dealt.Length; i++)
            {
                if (!string.Equals(dealt[i].id, id, StringComparison.OrdinalIgnoreCase)) continue;
                index = i;
                break;
            }

            if (index < 0)
                throw new ArgumentException(
                    $"No dealt faction has id '{id}'. This deal has: {string.Join(", ", dealt.Select(faction => faction.id))}.",
                    nameof(id));
            (dealt[index], dealt[0]) = (dealt[0], dealt[index]);
        }

        internal List<LocaleSky> DrawableLocales() =>
            localePool.Except(sectors.Where(row => !row.random).Select(row => row.locale)).ToList();
    }

    [Serializable]
    public class SectorEntry
    {
        public Sector prefab;

        [Tooltip("Locale prefab supplying this sector's sky layers, lighting and audio. Required for any " +
                 "sector a player sees unless the row is Random; only headless rows leave it unassigned.")]
        public LocaleSky locale;

        [Tooltip("Draw this sector's locale from the run's pool once per run instead of naming one.")]
        public bool random;

        [Tooltip("The side this sector's enemies belong to: its waves, hunt and elite fly that faction's ships. " +
                 "A presented run deals the rows' factions out in a fresh order at its start.")]
        [Stat] public Faction faction;

        [Tooltip("How strong the elite the sector ends at is; it flies the row's faction under that faction's elite name. " +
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

        [Tooltip("Places one giant rock near the start, a little off the hunt's patrol route: indestructible, " +
                 "dead-still terrain the player flies around, crashes into and hides behind. Off for a sector " +
                 "without one; the layout must carry a giant rock element for it to appear.")]
        [Stat] public bool giantRock;

        [Tooltip("Places the Listening Arc on the hunt's opening route: two solid cliff shoulders with a flyable gap " +
                 "between them, a bank of Veil receivers in one cliff, and a tilted relay past the gap that the bank " +
                 "pulses toward. Off for a sector without it; the layout must carry a Listening Arc element for it " +
                 "to appear.")]
        [Stat] public bool listeningArc;

        [Tooltip("Asteroid field preset, for a layout whose field names none of its own.")]
        public AsteroidFieldSettings field;

        /// <summary>A copy of this row showing <paramref name="shown"/>, Random only when <paramref name="drawn"/>.</summary>
        public SectorEntry WithLocale(LocaleSky shown, bool drawn = false)
        {
            var copy = (SectorEntry)MemberwiseClone();
            copy.locale = shown;
            copy.random = drawn;
            return copy;
        }

        public SectorEntry WithFaction(Faction dealt)
        {
            var copy = (SectorEntry)MemberwiseClone();
            copy.faction = dealt;
            return copy;
        }
    }
}
