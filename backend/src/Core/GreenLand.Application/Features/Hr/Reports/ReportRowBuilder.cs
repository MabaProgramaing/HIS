using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>Tiny shared plumbing every concrete report handler under Features/Hr/Reports uses to build its
/// <see cref="ReportResultDto"/> page -- not a report-builder engine itself (each handler still hardcodes
/// its own columns, filters, and data source), just the trivial row-shaping/paging boilerplate that would
/// otherwise be copy-pasted into every one of them.</summary>
public static class ReportRowBuilder
{
    public static Dictionary<string, object?> Row(IReadOnlyList<ReportColumn> columns, params object?[] values)
    {
        var row = new Dictionary<string, object?>();

        for (var i = 0; i < columns.Count; i++)
            row[columns[i].Key] = i < values.Length ? values[i] : null;

        return row;
    }

    public static ReportResultDto Paginate(
        IReadOnlyList<ReportColumn> columns, IEnumerable<Dictionary<string, object?>> data, int pageNumber, int pageSize)
    {
        var all = data.ToList();

        var page = all
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Cast<IReadOnlyDictionary<string, object?>>()
            .ToList();

        return new ReportResultDto(columns, page, all.Count, pageNumber, pageSize);
    }
}
