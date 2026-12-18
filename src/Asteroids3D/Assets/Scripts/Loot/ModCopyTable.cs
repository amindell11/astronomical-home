using System;
using System.Collections.Generic;
using Utils;

namespace Loot
{
    /// <summary>
    /// The parsed mod copy file, the canonical CSV of every lull mod's card words, keyed by asset name.
    /// A bad row fails the parse by name. A stat mod's row leaves Effect blank, because that mod writes
    /// its own effect line from its live numbers.
    /// </summary>
    public sealed class ModCopyTable
    {
        private const string FileLabel = "mod copy file";

        private readonly Dictionary<string, ModCopy> rows;

        private ModCopyTable(Dictionary<string, ModCopy> rows) => this.rows = rows;

        public IReadOnlyCollection<string> Assets => rows.Keys;

        public static ModCopyTable Parse(string csv)
        {
            if (csv == null) throw new ArgumentNullException(nameof(csv));

            var records = Csv.Records(csv, FileLabel);
            var header = records[0];
            var assetColumn = Csv.Column(header, "Asset", FileLabel);
            var displayNameColumn = Csv.Column(header, "DisplayName", FileLabel);
            var effectColumn = Csv.Column(header, "Effect", FileLabel);

            var rows = new Dictionary<string, ModCopy>();
            for (var i = 1; i < records.Count; i++)
            {
                var cells = records[i];
                if (cells.Count != header.Count)
                    throw new FormatException(
                        $"Mod copy file row {i} has {cells.Count} cells; the header has {header.Count}.");

                var asset = cells[assetColumn];
                if (string.IsNullOrWhiteSpace(asset))
                    throw new FormatException($"Mod copy file row {i} has no Asset.");

                var displayName = cells[displayNameColumn];
                if (string.IsNullOrWhiteSpace(displayName))
                    throw new FormatException($"Mod copy for '{asset}' has no DisplayName.");

                if (!rows.TryAdd(asset, new ModCopy(displayName, cells[effectColumn])))
                    throw new FormatException($"Mod copy file Asset '{asset}' appears twice.");
            }

            return new ModCopyTable(rows);
        }

        public ModCopy Find(string asset) =>
            rows.TryGetValue(asset, out var copy)
                ? copy
                : throw new InvalidOperationException($"The mod copy file has no row for lull mod '{asset}'.");
    }

    public sealed class ModCopy
    {
        public ModCopy(string displayName, string effect)
        {
            DisplayName = displayName;
            Effect = effect;
        }

        public string DisplayName { get; }
        public string Effect { get; }
    }
}
