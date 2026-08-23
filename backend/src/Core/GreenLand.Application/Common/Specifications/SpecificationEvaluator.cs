using GreenLand.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Specifications;

public static class SpecificationEvaluator<T> where T : AuditableEntity
{
    public static IQueryable<T> GetQuery(IQueryable<T> inputQuery, ISpecification<T> spec)
    {
        var query = inputQuery;

        if (spec.IgnoreQueryFilters)
            query = query.IgnoreQueryFilters();

        if (spec.Criteria is not null)
            query = query.Where(spec.Criteria);

        query = spec.Includes.Aggregate(query, (current, include) => current.Include(include));
        query = spec.IncludeStrings.Aggregate(query, (current, include) => current.Include(include));

        if (spec.OrderBy is not null)
            query = query.OrderBy(spec.OrderBy);
        else if (spec.OrderByDescending is not null)
            query = query.OrderByDescending(spec.OrderByDescending);

        if (spec.IsKeysetPagingEnabled)
        {
            if (spec.KeysetAfterId is { } afterId)
                query = query.Where(e => e.Id.CompareTo(afterId) > 0);

            if (spec.OrderBy is null && spec.OrderByDescending is null)
                query = query.OrderBy(e => e.Id);

            query = query.Take(spec.KeysetPageSize);
        }
        else if (spec.IsOffsetPagingEnabled)
        {
            query = query.Skip(spec.Skip).Take(spec.Take);
        }

        if (spec.AsNoTracking)
            query = query.AsNoTracking();

        return query;
    }
}
