using System.Linq.Expressions;

namespace GreenLand.Application.Common.Specifications;

public abstract class BaseSpecification<T>(Expression<Func<T, bool>>? criteria = null) : ISpecification<T>
{
    public Expression<Func<T, bool>>? Criteria { get; } = criteria;

    public List<Expression<Func<T, object>>> Includes { get; } = [];

    public List<string> IncludeStrings { get; } = [];

    public Expression<Func<T, object>>? OrderBy { get; private set; }

    public Expression<Func<T, object>>? OrderByDescending { get; private set; }

    public bool AsNoTracking { get; private set; } = true;

    public bool IgnoreQueryFilters { get; private set; }

    public int Skip { get; private set; }

    public int Take { get; private set; }

    public bool IsOffsetPagingEnabled { get; private set; }

    public Guid? KeysetAfterId { get; private set; }

    public int KeysetPageSize { get; private set; }

    public bool IsKeysetPagingEnabled { get; private set; }

    protected void AddInclude(Expression<Func<T, object>> includeExpression) => Includes.Add(includeExpression);

    protected void AddInclude(string includeString) => IncludeStrings.Add(includeString);

    protected void ApplyOrderBy(Expression<Func<T, object>> orderByExpression) => OrderBy = orderByExpression;

    protected void ApplyOrderByDescending(Expression<Func<T, object>> orderByDescendingExpression) =>
        OrderByDescending = orderByDescendingExpression;

    protected void ApplyTracking() => AsNoTracking = false;

    protected void ApplyIgnoreQueryFilters() => IgnoreQueryFilters = true;

    protected void ApplyOffsetPaging(int skip, int take)
    {
        Skip = skip;
        Take = take;
        IsOffsetPagingEnabled = true;
    }

    protected void ApplyKeysetPaging(Guid? afterId, int pageSize)
    {
        KeysetAfterId = afterId;
        KeysetPageSize = pageSize;
        IsKeysetPagingEnabled = true;
    }
}
