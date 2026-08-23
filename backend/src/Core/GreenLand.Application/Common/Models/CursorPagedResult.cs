namespace GreenLand.Application.Common.Models;

public sealed class CursorPagedResult<T>(IReadOnlyList<T> items, Guid? nextCursor)
{
    public IReadOnlyList<T> Items { get; } = items;

    public Guid? NextCursor { get; } = nextCursor;

    public bool HasMore => NextCursor is not null;
}
