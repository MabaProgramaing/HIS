namespace GreenLand.Application.Common.Models;

/// <summary>Which side of the soft-delete line a list query should return. See <see cref="Queries.DeletedFilterQueryExtensions"/>.</summary>
public enum DeletedFilter
{
    /// <summary>Not deleted -- the default global query filter behaviour. Every list endpoint that doesn't opt in stays on this.</summary>
    ActiveOnly = 0,
    DeletedOnly = 1,
    All = 2,
}
