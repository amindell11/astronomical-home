using System;
using System.Collections.Generic;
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

        public IReadOnlyList<SectorEntry> Sectors => sectors;

        public static SectorRun Create(params SectorEntry[] rows)
        {
            var run = CreateInstance<SectorRun>();
            run.sectors = rows ?? throw new ArgumentNullException(nameof(rows));
            return run;
        }

        /// <summary>
        /// One resolved row per slot. Factions are shuffled, then each Random row draws a sky from the
        /// faction that landed in its slot. The row's other fields stay with the slot.
        /// </summary>
        public SectorEntry[] Deal(System.Random random, string firstFactionId = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            CheckLocales();
            var factions = new Faction[sectors.Length];
            for (var i = 0; i < sectors.Length; i++) factions[i] = sectors[i].faction;
            // Fisher-Yates before any locale draw, so a seed's faction order stays fixed.
            for (var i = factions.Length - 1; i > 0; i--)
            {
                var pick = random.Next(i + 1);
                (factions[i], factions[pick]) = (factions[pick], factions[i]);
            }
            MoveFirst(factions, firstFactionId);

            var used = ReservedLocales();
            var dealt = new SectorEntry[sectors.Length];
            for (var i = 0; i < sectors.Length; i++)
            {
                var row = sectors[i];
                var locale = row.random ? DrawLocale(factions[i], used, random) : row.locale;
                if (locale) used.Add(locale);
                dealt[i] = row.WithFaction(factions[i]).WithLocale(locale);
            }
            return dealt;
        }

        public void CheckLocales()
        {
            var randomRows = 0;
            for (var i = 0; i < sectors.Length; i++)
                if (sectors[i].random) randomRows++;
            if (randomRows == 0) return;

            for (var i = 0; i < sectors.Length; i++)
            {
                if (!sectors[i].random || sectors[i].faction) continue;
                throw new InvalidOperationException("A Random row names no faction, so its locale cannot be drawn.");
            }

            var reserved = ReservedLocales();
            var seen = new HashSet<Faction>();
            for (var i = 0; i < sectors.Length; i++)
            {
                var faction = sectors[i].faction;
                if (!faction || !seen.Add(faction)) continue;
                var copies = 0;
                for (var j = 0; j < sectors.Length; j++)
                    if (sectors[j].faction == faction) copies++;
                RequireDrawable(faction, reserved, Math.Min(copies, randomRows));
            }
        }

        private HashSet<LocaleSky> ReservedLocales()
        {
            var reserved = new HashSet<LocaleSky>();
            for (var i = 0; i < sectors.Length; i++)
                if (!sectors[i].random && sectors[i].locale) reserved.Add(sectors[i].locale);
            return reserved;
        }

        private static void RequireDrawable(Faction faction, HashSet<LocaleSky> reserved, int slots)
        {
            if (faction.locales != null)
            {
                foreach (var locale in faction.locales)
                {
                    if (locale) continue;
                    throw new InvalidOperationException($"Faction '{faction.name}' has an empty locale entry.");
                }
            }

            var drawable = Drawable(faction, reserved);
            if (drawable.Count >= slots) return;
            if (drawable.Count == 0)
                throw new InvalidOperationException($"Faction '{faction.name}' lists no locale a Random row can draw.");
            throw new InvalidOperationException(
                $"Faction '{faction.name}' lists {drawable.Count} locales a Random row can draw, and a run can deal it onto {slots} Random rows.");
        }

        private static LocaleSky DrawLocale(Faction faction, HashSet<LocaleSky> used, System.Random random)
        {
            if (!faction)
                throw new InvalidOperationException("A Random row names no faction, so its locale cannot be drawn.");
            var drawable = Drawable(faction, used);
            if (drawable.Count == 0)
                throw new InvalidOperationException($"Faction '{faction.name}' lists no locale a Random row can draw.");
            return drawable[random.Next(drawable.Count)];
        }

        private static List<LocaleSky> Drawable(Faction faction, HashSet<LocaleSky> used)
        {
            var drawable = new List<LocaleSky>();
            if (faction.locales == null) return drawable;
            foreach (var locale in faction.locales)
            {
                if (!locale || used.Contains(locale) || drawable.Contains(locale)) continue;
                drawable.Add(locale);
            }
            return drawable;
        }

        private static void MoveFirst(Faction[] dealt, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var index = -1;
            for (var i = 0; i < dealt.Length; i++)
            {
                if (!dealt[i] || !string.Equals(dealt[i].id, id, StringComparison.OrdinalIgnoreCase)) continue;
                index = i;
                break;
            }

            if (index < 0)
                throw new ArgumentException(
                    $"No dealt faction has id '{id}'. This deal has: {Ids(dealt)}.", nameof(id));
            (dealt[index], dealt[0]) = (dealt[0], dealt[index]);
        }

        private static string Ids(Faction[] dealt)
        {
            var ids = new string[dealt.Length];
            for (var i = 0; i < dealt.Length; i++) ids[i] = dealt[i] ? dealt[i].id : "none";
            return string.Join(", ", ids);
        }

        private void OnValidate() => CheckLocales();
    }

    [Serializable]
    public class SectorEntry
    {
        public Sector prefab;

        [Tooltip("Locale prefab supplying this sector's sky layers, lighting and audio. Required for any " +
                 "sector a player sees unless the row is Random; only headless rows leave it unassigned.")]
        public LocaleSky locale;

        [Tooltip("Draw this sector's sky from the faction dealt into this slot, one of that faction's locales, " +
                 "once per run, never repeating a sky. Off: this row keeps the locale named above.")]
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
