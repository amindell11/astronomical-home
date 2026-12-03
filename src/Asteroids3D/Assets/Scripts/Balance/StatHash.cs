using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Loot;
using Ships;
using Ships.Loadout;
using Substrate.Sessions;
using Object = UnityEngine.Object;

namespace Balance
{
    /// <summary>
    /// Hashes the balance numbers a ship, or a whole run, is built from. The walk starts at an object,
    /// reads its <see cref="StatAttribute"/> fields and follows the marked references, so it knows no
    /// weapon's or module's fields and works on a prefab asset, where Awake never ran. Every number
    /// becomes one <c>asset/Type.field=value</c> line and every reference one line naming what it
    /// points at; the sorted, de-duplicated lines are the text both hashes are taken over, so neither
    /// depends on list order. A list nested in an entry sorts the same way and keeps repeats, so a
    /// repeat moves the hash and the order does not, unless its field is marked Ordered. Nothing about values is cached: an inspector
    /// edit gives a new hash.
    /// Why marks, and what each hash covers: https://github.com/amindell11/astronomical-home/issues/772#issuecomment-5905846586
    /// </summary>
    public static class StatHash
    {
        private const int HashBytes = 8;
        private const string CloneSuffix = "(Clone)";
        private const BindingFlags DeclaredInstanceFields =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<Type, FieldInfo[]> statFieldsByType = new();

        /// <summary>The hash of one item's own numbers: a hull, a module, a weapon, a wave director.</summary>
        public static string Of(Object item) => Digest(Lines(item));

        /// <summary>The loadout stat hash; the same on a spawned instance and on its prefab asset.</summary>
        public static string OfLoadout(Ship ship) => Of(ship);

        /// <summary>The stat fingerprint: the hangar's offer, the lull mod pool, each run sector with its layout and pacing in order, and the kill refills.</summary>
        public static string OfSetting(ItemSubset hangarOffer, LullModPool lullMods, IEnumerable<RunSector> sectors,
            float minionKillHeal, float rivalKillHeal) =>
            Digest(SettingLines(hangarOffer, lullMods, sectors, minionKillHeal, rivalKillHeal));

        /// <summary>The stat fingerprint of a staged deal: each dealt sector's layout, faction and pacing in deal order, and the rest as <see cref="OfSetting(ItemSubset, LullModPool, IEnumerable{RunSector}, float, float)"/>.</summary>
        public static string OfSetting(ItemSubset hangarOffer, LullModPool lullMods, IEnumerable<DealtSector> flown,
            float minionKillHeal, float rivalKillHeal) =>
            Digest(SettingLines(hangarOffer, lullMods, flown.Select(FlownLines), minionKillHeal, rivalKillHeal));

        internal static SortedSet<string> Lines(Object item)
        {
            var lines = NewLines();
            Visit(item, lines, new HashSet<Object>());
            return lines;
        }

        internal static SortedSet<string> SettingLines(ItemSubset hangarOffer, LullModPool lullMods,
            IEnumerable<RunSector> sectors, float minionKillHeal, float rivalKillHeal) =>
            SettingLines(hangarOffer, lullMods, sectors.Select(RunSectorLines), minionKillHeal, rivalKillHeal);

        private static SortedSet<string> SettingLines(ItemSubset hangarOffer, LullModPool lullMods,
            IEnumerable<SortedSet<string>> sectors, float minionKillHeal, float rivalKillHeal)
        {
            var lines = NewLines();
            Visit(hangarOffer, lines, new HashSet<Object>());
            Visit(lullMods, lines, new HashSet<Object>());

            // Keyed by position, so the run's order and its repeats are part of the setting.
            var index = 0;
            foreach (var sectorLines in sectors)
            {
                foreach (var line in sectorLines)
                    lines.Add($"sector[{index}]/{line}");
                index++;
            }
            lines.Add($"setting/minionKillHeal={Format(minionKillHeal)}");
            lines.Add($"setting/rivalKillHeal={Format(rivalKillHeal)}");
            return lines;
        }

        private static SortedSet<string> RunSectorLines(RunSector sector)
        {
            var lines = NewLines();
            var visited = new HashSet<Object>();
            Visit(sector.Layout, lines, visited);
            Visit(sector, lines, visited);
            return lines;
        }

        private static SortedSet<string> FlownLines(DealtSector dealt)
        {
            var lines = NewLines();
            var visited = new HashSet<Object>();
            Visit(dealt.Layout, lines, visited);
            Read($"{dealt.Name}/{nameof(DealtSector)}.{nameof(DealtSector.Faction)}", dealt.Faction, lines, visited);
            Read($"{dealt.Name}/{nameof(DealtSector)}.{nameof(DealtSector.Pacing)}", dealt.Pacing.ToBlock(), lines, visited);
            return lines;
        }

        // Ordinal, so the sort never depends on the machine's culture.
        private static SortedSet<string> NewLines() => new(StringComparer.Ordinal);

        private static void Visit(Object source, ISet<string> lines, ISet<Object> visited)
        {
            if (!source || !visited.Add(source)) return;

            var asset = AssetName(source);
            var type = source.GetType();
            foreach (var field in StatFields(type))
                Read($"{asset}/{type.Name}.{field.Name}", field.GetValue(source), lines, visited,
                    field.GetCustomAttribute<StatAttribute>().Ordered);
        }

        private static void Read(string key, object value, ISet<string> lines, ISet<Object> visited,
            bool ordered = false)
        {
            if (value is IList items)
            {
                for (var i = 0; i < items.Count; i++)
                    Read(ordered ? $"{key}[{i}]" : key, items[i], lines, visited);
                return;
            }

            var text = Text(key, value, lines, visited, false);
            if (text != null) lines.Add($"{key}={text}");
        }

        private static string Text(string key, object value, ISet<string> lines, ISet<Object> visited, bool ordered)
        {
            switch (value)
            {
                case null:
                    return null;
                case Object reference:
                    if (!reference) return null;
                    Visit(reference, lines, visited);
                    return AssetName(reference);
                case IList items:
                    var entries = new List<string>(items.Count);
                    foreach (var item in items)
                        entries.Add(Text(key, item, lines, visited, false) ?? "");
                    if (!ordered) entries.Sort(StringComparer.Ordinal);
                    return "[" + string.Join(",", entries) + "]";
            }

            var number = Format(value);
            if (number != null) return number;

            var fields = StatFields(value.GetType());
            if (fields.Length == 0)
                throw new NotSupportedException(
                    $"[Stat] on {key}: {value.GetType().Name} is not a number, a reference, a list, or a type with [Stat] fields.");

            // One line per entry keeps its fields paired, whatever order the list is in.
            var parts = new List<string>(fields.Length);
            foreach (var field in fields)
                parts.Add($"{field.Name}={Text(key, field.GetValue(value), lines, visited, field.GetCustomAttribute<StatAttribute>().Ordered)}");
            parts.Sort(StringComparer.Ordinal);
            return "{" + string.Join(",", parts) + "}";
        }

        private static string Format(object value) => value switch
        {
            float number => number.ToString("R", CultureInfo.InvariantCulture),
            int number => number.ToString(CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            Enum choice => choice.ToString(),
            _ => null,
        };

        // Instantiate appends the clone suffix; dropping it lets an instance and its prefab hash alike.
        private static string AssetName(Object source) => source.name.Replace(CloneSuffix, string.Empty);

        private static FieldInfo[] StatFields(Type type)
        {
            if (statFieldsByType.TryGetValue(type, out var cached)) return cached;

            var found = new List<FieldInfo>();
            for (var declaring = type; declaring != null; declaring = declaring.BaseType)
                foreach (var field in declaring.GetFields(DeclaredInstanceFields))
                    if (field.IsDefined(typeof(StatAttribute), false))
                        found.Add(field);
            return statFieldsByType[type] = found.ToArray();
        }

        private static string Digest(IEnumerable<string> lines)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
            var hex = new StringBuilder(HashBytes * 2);
            for (var i = 0; i < HashBytes; i++)
                hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            return hex.ToString();
        }
    }
}
