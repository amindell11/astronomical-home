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
        /// One resolved row per slot. Sector kinds are shuffled, then each slot without a named sky
        /// draws one from the kind that landed there. Layout and pacing stay with the slot.
        /// </summary>
        public SectorEntry[] Deal(System.Random random, string firstFactionId = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            CheckKinds();
            var kinds = new SectorKind[sectors.Length];
            for (var i = 0; i < sectors.Length; i++) kinds[i] = sectors[i].kind;
            // Fisher-Yates before any locale draw, so a seed's kind order stays fixed.
            for (var i = kinds.Length - 1; i > 0; i--)
            {
                var pick = random.Next(i + 1);
                (kinds[i], kinds[pick]) = (kinds[pick], kinds[i]);
            }
            MoveFirst(kinds, firstFactionId);

            var used = ReservedLocales();
            var dealt = new SectorEntry[sectors.Length];
            for (var i = 0; i < sectors.Length; i++)
            {
                var row = sectors[i];
                var locale = row.locale ? row.locale : DrawLocale(kinds[i], used, random);
                if (locale) used.Add(locale);
                dealt[i] = row.WithKind(kinds[i]).WithLocale(locale);
            }
            return dealt;
        }

        public void CheckKinds()
        {
            var drawing = 0;
            for (var i = 0; i < sectors.Length; i++)
                if (!sectors[i].locale) drawing++;

            var seen = new HashSet<SectorKind>();
            for (var i = 0; i < sectors.Length; i++)
            {
                var kind = sectors[i].kind;
                if (!kind)
                {
                    if (!sectors[i].locale)
                        throw new InvalidOperationException($"Row {i} of sector run '{name}' names no sector kind.");
                    continue;
                }
                if (!seen.Add(kind)) continue;
                kind.CheckLocales();
                var copies = 0;
                for (var j = 0; j < sectors.Length; j++)
                    if (sectors[j].kind == kind) copies++;
                var needed = Math.Min(copies, drawing);
                if (kind.LocaleCount >= needed) continue;
                throw new InvalidOperationException(
                    $"Sector kind '{kind.name}' lists {kind.LocaleCount} locales, and a run can deal it onto {needed} slots that draw.");
            }
        }

        private HashSet<LocaleSky> ReservedLocales()
        {
            var reserved = new HashSet<LocaleSky>();
            for (var i = 0; i < sectors.Length; i++)
                if (sectors[i].locale) reserved.Add(sectors[i].locale);
            return reserved;
        }

        private static LocaleSky DrawLocale(SectorKind kind, HashSet<LocaleSky> used, System.Random random)
        {
            var drawable = kind.Drawable(used);
            if (drawable.Count == 0)
                throw new InvalidOperationException($"Sector kind '{kind.name}' lists no locale this run can draw.");
            return drawable[random.Next(drawable.Count)];
        }

        private static void MoveFirst(SectorKind[] dealt, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var index = -1;
            for (var i = 0; i < dealt.Length; i++)
            {
                var faction = dealt[i] ? dealt[i].faction : null;
                if (!faction || !string.Equals(faction.id, id, StringComparison.OrdinalIgnoreCase)) continue;
                index = i;
                break;
            }

            if (index < 0)
                throw new ArgumentException(
                    $"No dealt sector kind has faction id '{id}'. This deal has: {Ids(dealt)}.", nameof(id));
            (dealt[index], dealt[0]) = (dealt[0], dealt[index]);
        }

        private static string Ids(SectorKind[] dealt)
        {
            var ids = new string[dealt.Length];
            for (var i = 0; i < dealt.Length; i++)
                ids[i] = dealt[i] && dealt[i].faction ? dealt[i].faction.id : "none";
            return string.Join(", ", ids);
        }

        private void OnValidate() => CheckKinds();
    }

    [Serializable]
    public class SectorEntry
    {
        public Sector prefab;

        [Tooltip("Optional sky this slot always shows. Empty: the run draws one from the sector kind dealt into the slot, and does not repeat a sky in the run.")]
        public LocaleSky locale;

        [Tooltip("Where this slot can be: the faction fought there, the skies it can draw, and its rocks, scenery, stations and jump gate. " +
                 "A presented run deals the rows' sector kinds into the slots in a fresh order. Layout, elite and pacing stay on the slot.")]
        [Stat] public SectorKind kind;

        public Faction faction => kind ? kind.faction : null;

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

        /// <summary>A copy of this row showing <paramref name="shown"/>.</summary>
        public SectorEntry WithLocale(LocaleSky shown)
        {
            var copy = (SectorEntry)MemberwiseClone();
            copy.locale = shown;
            return copy;
        }

        public SectorEntry WithKind(SectorKind dealt)
        {
            var copy = (SectorEntry)MemberwiseClone();
            copy.kind = dealt;
            return copy;
        }
    }
}
