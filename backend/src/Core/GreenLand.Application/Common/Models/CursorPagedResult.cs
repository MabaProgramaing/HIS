namespace GreenLand.Application.Common.Models;

public sealed class CursorPagedResult<T>(IReadOnlyList<T> items, Guid? nextCursor, int? totalCount = null)
{
    public IReadOnlyList<T> Items { get; } = items;

    public Guid? NextCursor { get; } = nextCursor;

    public bool HasMore => NextCursor is not null;

    /// <summary>
    /// How many rows match the filters, across every page -- not just this one.
    /// </summary>
    /// <remarks>
    /// Null means the endpoint does not count. Callers must treat that as "unknown" rather than as
    /// zero, and must not fall back to <see cref="Items"/>.Count: a client that counts the rows it
    /// was handed reports the page size, which under cursor paging is a number that looks like a
    /// total and is not one. That defect reached production on six inventory screens -- a recall
    /// page summed one page of blocked quantities and presented it as the facility's total exposure.
    ///
    /// It is deliberately opt-in. A count is a second query over the same filters, and on the large
    /// append-only tables (the stock ledger, the audit log) that is a scan nobody asked for on a
    /// screen that only ever pages forward.
    /// </remarks>
    public int? TotalCount { get; } = totalCount;
}
