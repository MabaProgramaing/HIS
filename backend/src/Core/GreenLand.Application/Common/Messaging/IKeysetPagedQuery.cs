namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// A list query that pages by cursor and can be re-issued for the next page. Implemented by the
/// inventory list records with one line -- <c>this with { AfterId = afterId, PageSize = pageSize }</c>
/// -- so an export can walk the whole result set through the very same handler, filters and facility
/// scope the screen used, instead of a second "all rows" code path that would drift from the first.
/// </summary>
public interface IKeysetPagedQuery
{
    Guid? AfterId { get; }

    int PageSize { get; }

    /// <summary>The same query, positioned after <paramref name="afterId"/> with <paramref name="pageSize"/> rows.</summary>
    object WithPage(Guid? afterId, int pageSize);
}
