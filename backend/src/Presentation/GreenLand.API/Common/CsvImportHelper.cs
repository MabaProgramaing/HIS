using System.Text;

namespace GreenLand.API.Common;

/// <summary>
/// Minimal, reusable CSV reader for bulk-import uploads (spec §130-ish migration tooling) -- the counterpart
/// to <see cref="CsvExportHelper"/>. Hand-rolled rather than a third-party library, matching that file's own
/// precedent; handles RFC 4180 quoting (quoted fields, embedded commas/newlines, escaped "" quotes), the
/// realistic edge cases a spreadsheet export can actually produce.
/// </summary>
public static class CsvImportHelper
{
    public static IReadOnlyList<IReadOnlyDictionary<string, string>> ParseRows(Stream csvStream)
    {
        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var records = ParseRecords(reader.ReadToEnd());

        if (records.Count == 0)
            return [];

        var header = records[0];
        var rows = new List<IReadOnlyDictionary<string, string>>();

        for (var i = 1; i < records.Count; i++)
        {
            var record = records[i];

            if (record.Count == 1 && record[0].Length == 0)
                continue; // a trailing blank line

            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (var c = 0; c < header.Count; c++)
                row[header[c].Trim()] = c < record.Count ? record[c] : string.Empty;

            rows.Add(row);
        }

        return rows;
    }

    private static List<List<string>> ParseRecords(string text)
    {
        var records = new List<List<string>>();
        var currentRecord = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var i = 0;

        while (i < text.Length)
        {
            var ch = text[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;
                    continue;
                }

                field.Append(ch);
                i++;
                continue;
            }

            switch (ch)
            {
                case '"':
                    inQuotes = true;
                    i++;
                    break;

                case ',':
                    currentRecord.Add(field.ToString());
                    field.Clear();
                    i++;
                    break;

                case '\r':
                    i++;
                    break;

                case '\n':
                    currentRecord.Add(field.ToString());
                    field.Clear();
                    records.Add(currentRecord);
                    currentRecord = [];
                    i++;
                    break;

                default:
                    field.Append(ch);
                    i++;
                    break;
            }
        }

        if (field.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(field.ToString());
            records.Add(currentRecord);
        }

        return records;
    }
}
