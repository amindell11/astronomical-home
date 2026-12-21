using System;
using System.Collections.Generic;
using System.Text;

namespace Utils
{
    /// <summary>
    /// Reads RFC 4180 text into records, header first. Blank lines are skipped, and unquoted cells are
    /// trimmed. The file label names the source in a failure.
    /// </summary>
    public static class Csv
    {
        public static List<List<string>> Records(string csv, string file)
        {
            var records = new List<List<string>>();
            var record = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            var fieldQuoted = false;

            void AddField()
            {
                record.Add(fieldQuoted ? field.ToString() : field.ToString().Trim());
                field.Clear();
                fieldQuoted = false;
            }

            void EndRecord()
            {
                if (record.Count == 0 && !fieldQuoted && field.ToString().Trim().Length == 0)
                {
                    field.Clear();
                    return;
                }

                AddField();
                records.Add(record);
                record = new List<string>();
            }

            var i = 0;
            while (i < csv.Length)
            {
                var c = csv[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"')
                        {
                            field.Append('"');
                            i += 2;
                            continue;
                        }

                        quoted = false;
                        i++;
                        continue;
                    }

                    field.Append(c);
                    i++;
                    continue;
                }

                if (c == ',')
                {
                    AddField();
                    i++;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    i++;
                    EndRecord();
                    continue;
                }

                if (c == '"' && field.Length == 0)
                {
                    quoted = true;
                    fieldQuoted = true;
                    i++;
                    continue;
                }

                field.Append(c);
                i++;
            }

            if (quoted) throw new FormatException($"The {file} has an unclosed quote.");

            EndRecord();
            if (records.Count == 0) throw new FormatException($"The {file} has no header row.");
            return records;
        }

        public static int Column(List<string> header, string name, string file)
        {
            for (var i = 0; i < header.Count; i++)
                if (header[i] == name) return i;
            throw new FormatException($"The {file}'s table has no '{name}' column.");
        }
    }
}
