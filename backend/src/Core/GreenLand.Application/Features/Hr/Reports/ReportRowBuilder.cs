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

    /// <summary>
    /// Pages an already-built sequence of rows.
    ///
    /// <para>
    /// <b>This pages a materialised list, not a database query (HIS-208).</b> It was reported as "pages with
    /// no ordering, so PostgreSQL can repeat or omit rows" — that is true of an unordered SQL page and is
    /// <b>not true here</b>: <c>data.ToList()</c> fixes the sequence, and <c>Skip</c>/<c>Take</c> over a
    /// <see cref="List{T}"/> are deterministic by construction. There is also no key to order by — a row is
    /// a <c>Dictionary&lt;string, object?&gt;</c> whose columns each report chooses for itself — and picking
    /// one would silently change every report's sort order, which is a product decision.
    /// </para>
    ///
    /// <para>
    /// <b>So the determinism lives in the caller, and that is the contract</b>: pass a <i>totally</i> ordered
    /// sequence. A caller that materialises an unordered query and then sorts it in memory by a non-unique
    /// key is still unstable between requests — LINQ-to-Objects sorts stably, so the tie order is whatever
    /// arbitrary order the database returned that time. Several report handlers do exactly that; their sorts
    /// are over grouped aggregates with no row identity, so they need judgement per report rather than a
    /// mechanical tiebreaker, and they are recorded as a follow-up rather than changed here.
    /// </para>
    /// </summary>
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
