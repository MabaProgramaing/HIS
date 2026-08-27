using System.Globalization;
using System.Text;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.API.Common;

/// <summary>
/// Minimal, reusable CSV writer for report exports (spec §106's "Export: CSV"). No Excel/PDF export exists
/// anywhere in this codebase, so this deliberately covers CSV only -- see the HR roadmap's deferred-work
/// notes for Excel/PDF, scheduled reports, and saved views.
/// </summary>
public static class CsvExportHelper
{
    public static byte[] ToCsvBytes(ReportResultDto report)
    {
        var builder = new StringBuilder();

        builder.AppendLine(string.Join(',', report.Columns.Select(c => Escape(c.Label))));

        foreach (var row in report.Rows)
        {
            var cells = report.Columns.Select(c => Escape(FormatValue(row.GetValueOrDefault(c.Key))));
            builder.AppendLine(string.Join(',', cells));
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset dt => dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => value.ToString() ?? string.Empty
    };

    private static string Escape(string value)
    {
        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0)
            return value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
