using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Common;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Infrastructure.Repositories;

public sealed class GenericRepository<T>(ApplicationDbContext dbContext) : IGenericRepository<T>
    where T : AuditableEntity
{
    private readonly DbSet<T> _set = dbContext.Set<T>();

    public Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _set.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<T?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken cancellationToken = default) =>
        _set.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<T?> FirstOrDefaultAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        SpecificationEvaluator<T>.GetQuery(_set, specification).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<T>> ListAsync(ISpecification<T> specification, CancellationToken cancellationToken = default) =>
        await SpecificationEvaluator<T>.GetQuery(_set, specification).ToListAsync(cancellationToken);

    public async Task<PagedResult<T>> ListWithOffsetPaginationAsync(
        ISpecification<T> specification, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var baseQuery = SpecificationEvaluator<T>.GetQuery(_set, specification);
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, totalCount, pageNumber, pageSize);
    }

    public async Task<CursorPagedResult<T>> ListWithKeysetPaginationAsync(
        ISpecification<T> specification, Guid? afterId, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _set.AsQueryable();

        if (specification.Criteria is not null)
            query = query.Where(specification.Criteria);

        if (afterId is { } id)
            query = query.Where(e => e.Id.CompareTo(id) > 0);

        var items = await query
            .OrderBy(e => e.Id)
            .Take(pageSize + 1)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var hasMore = items.Count > pageSize;
        var page = hasMore ? items[..pageSize] : items;
        var nextCursor = hasMore ? page[^1].Id : (Guid?)null;

        return new CursorPagedResult<T>(page, nextCursor);
    }

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default) =>
        await _set.AddAsync(entity, cancellationToken);

    public void Update(T entity) => _set.Update(entity);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _set.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (entity is null)
            return;

        entity.IsDeleted = true;
        entity.DeletedAt = DateTimeOffset.UtcNow;
        _set.Update(entity);
    }
}
