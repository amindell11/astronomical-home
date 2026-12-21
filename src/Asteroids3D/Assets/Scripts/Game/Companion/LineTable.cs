using System;
using System.Collections.Generic;
using System.Linq;
using Utils;

namespace Game.Companion
{
    /// <summary>
    /// The parsed line file, the canonical CSV in the repo.
    /// Only In game rows are kept. A bad row fails the parse by name.
    /// A pick is an exchange: an opening line and sometimes a reply.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1321
    /// </summary>
    public sealed class LineTable
    {
        public const string CompanionSpeaker = "Ellis";

        private const string FileLabel = "line file";
        private const string AfterAny = "any";
        private const string AfterEither = "either";

        private readonly List<Row> rows;

        private LineTable(List<Row> rows) => this.rows = rows;

        public IReadOnlyCollection<string> Factions =>
            rows.Select(row => row.Faction).Where(faction => faction.Length > 0).Distinct().ToArray();

        public static LineTable Parse(string csv, IReadOnlyList<LineSlot> slots)
        {
            var records = Csv.Records(csv, FileLabel);
            var header = records[0];
            var idColumn = Csv.Column(header, "ID", FileLabel);
            var momentColumn = Csv.Column(header, "Moment", FileLabel);
            var factionColumn = Csv.Column(header, "Faction", FileLabel);
            var speakerColumn = Csv.Column(header, "Speaker", FileLabel);
            var afterColumn = Csv.Column(header, "After", FileLabel);
            var lineColumn = Csv.Column(header, "Line", FileLabel);
            var statusColumn = Csv.Column(header, "Status", FileLabel);

            var kept = new List<Row>();
            var seen = new HashSet<string>();
            for (var i = 1; i < records.Count; i++)
            {
                var cells = records[i];
                if (cells.Count != header.Count)
                    throw new FormatException(
                        $"Line file row {i} has {cells.Count} cells; the header has {header.Count}.");

                var id = cells[idColumn];
                if (id.Length == 0)
                    throw new FormatException($"Line file row {i} has no ID.");
                if (!seen.Add(id))
                    throw new FormatException($"Line file ID '{id}' appears twice.");

                var status = cells[statusColumn];
                if (status == "Later" || status == "Draft" || status == "Cut") continue;
                if (status != "In game")
                    throw new FormatException(
                        $"Line '{id}' has status '{status}'; expected In game, Later, Draft or Cut.");

                var moment = cells[momentColumn];
                if (slots.All(slot => slot.Moment != moment))
                    throw new FormatException($"Line '{id}' names moment '{moment}', which has no line slot.");

                var speaker = cells[speakerColumn];
                if (string.IsNullOrWhiteSpace(speaker))
                    throw new FormatException($"Line '{id}' has no speaker.");

                var text = cells[lineColumn];
                if (string.IsNullOrWhiteSpace(text))
                    throw new FormatException($"Line '{id}' has no text.");

                kept.Add(new Row(id, moment, cells[factionColumn], speaker, cells[afterColumn], text));
            }

            Validate(kept);
            return new LineTable(kept);
        }

        public IReadOnlyList<SpokenLine> Pick(string moment, IReadOnlyDictionary<string, string> facts,
            Func<int, int> range, bool withReply, Func<string, bool> heard)
        {
            facts.TryGetValue("faction", out var faction);
            var openers = rows.FindAll(row =>
                row.Moment == moment && row.CanOpen && MatchesFaction(row, faction) && !heard(row.Id));
            if (openers.Count == 0) return Array.Empty<SpokenLine>();

            var opener = openers[range(openers.Count)];
            if (!withReply) return new[] { Spoken(opener) };

            var followers = rows.FindAll(row =>
                row.CanFollow(opener) && MatchesFaction(row, faction) && !heard(row.Id));
            if (followers.Count == 0) return new[] { Spoken(opener) };
            return new[] { Spoken(opener), Spoken(followers[range(followers.Count)]) };
        }

        private static void Validate(List<Row> kept)
        {
            foreach (var row in kept)
            {
                if (NamesRow(row.After))
                {
                    var target = kept.Find(other => other.Id == row.After) ?? throw new FormatException(
                        $"Line '{row.Id}' follows '{row.After}', which is not an In game line.");
                    if (target.Moment != row.Moment)
                        throw new FormatException(
                            $"Line '{row.Id}' follows '{row.After}', which speaks for another moment.");
                    if (target.Speaker == row.Speaker)
                        throw new FormatException(
                            $"Line '{row.Id}' follows '{row.After}', which has the same speaker.");
                    if (!target.CanOpen || !row.CanFollow(target))
                        throw new FormatException(
                            $"Line '{row.Id}' follows '{row.After}', which can never open for it.");
                }

                if (row.After == AfterAny && !kept.Exists(opener => opener.CanOpen && row.CanFollow(opener)))
                    throw new FormatException(
                        $"Line '{row.Id}' follows an opening line from another speaker, and its moment has none.");
            }
        }

        private static bool NamesRow(string after) =>
            after.Length != 0 && after != AfterAny && after != AfterEither;

        private static bool MatchesFaction(Row row, string faction) =>
            row.Faction.Length == 0 || row.Faction == faction;

        private static SpokenLine Spoken(Row row) => new SpokenLine(row.Id, row.Speaker, row.Text);

        private sealed class Row
        {
            public Row(string id, string moment, string faction, string speaker, string after, string text)
            {
                Id = id;
                Moment = moment;
                Faction = faction;
                Speaker = speaker;
                After = after;
                Text = text;
            }

            public string Id { get; }
            public string Moment { get; }
            public string Faction { get; }
            public string Speaker { get; }
            public string After { get; }
            public string Text { get; }

            public bool CanOpen => After.Length == 0 || After == AfterEither;

            public bool CanFollow(Row opener) =>
                Moment == opener.Moment
                && Speaker != opener.Speaker
                && (Faction.Length == 0 || opener.Faction.Length == 0 || Faction == opener.Faction)
                && (After == AfterAny || After == AfterEither || After == opener.Id);
        }
    }
}
