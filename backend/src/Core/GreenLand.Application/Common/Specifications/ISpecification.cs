using System.Linq.Expressions;

namespace GreenLand.Application.Common.Specifications;

public interface ISpecification<T>
{
    Expression<Func<T, bool>>? Criteria { get; }

    List<Expression<Func<T, object>>> Includes { get; }

    /// <summary>Dotted navigation paths (e.g. "Roles.Permissions") for includes Include() expressions can't reach.</summary>
    List<string> IncludeStrings { get; }

    Expression<Func<T, object>>? OrderBy { get; }

    Expression<Func<T, object>>? OrderByDescending { get; }

    bool AsNoTracking { get; }

    bool IgnoreQueryFilters { get; }

    int Skip { get; }

    int Take { get; }

    bool IsOffsetPagingEnabled { get; }

    Guid? KeysetAfterId { get; }

    int KeysetPageSize { get; }

    bool IsKeysetPagingEnabled { get; }
}
