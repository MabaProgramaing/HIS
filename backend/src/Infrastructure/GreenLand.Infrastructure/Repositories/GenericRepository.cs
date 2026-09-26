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

    /// <summary>
    /// The aggregate to work on, tracked. If this unit of work already holds it -- a handler that read
    /// it through the context, or a second command in the same scope -- that same instance comes back,
    /// so a read-then-update never observes two copies of one row and <see cref="Update"/> never
    /// collides with an instance the tracker already has. Read-only paths that want a detached copy
    /// go through a specification with <c>AsNoTracking</c>, not through here.
    /// </summary>
    public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Tracked(id, includeDeleted: false)
        ?? await _set.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<T?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken cancellationToken = default) =>
        Tracked(id, includeDeleted: true)
        ?? await _set.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    private T? Tracked(Guid id, bool includeDeleted) =>
        dbContext.ChangeTracker.Entries<T>()
            .Where(entry => entry.State != EntityState.Deleted && entry.State != EntityState.Detached)
            .Select(entry => entry.Entity)
            .FirstOrDefault(entity => entity.Id == id && (includeDeleted || !entity.IsDeleted));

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

    /// <summary>
    /// Attaches the aggregate as Modified. Specifications read AsNoTracking by default, so the
    /// instance handed here is often detached; naming it to the child-insert guard first says this
    /// UPDATE is deliberate rather than a child EF inferred out of a navigation (HIS-104). Only this
    /// object is named: anything new that the graph drags in with it is still the defect.
    /// </summary>
    public void Update(T entity)
    {
        dbContext.ChildInsertGuard.Allow(entity);
        _set.Update(entity);
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _set.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (entity is null)
            return;

        entity.IsDeleted = true;
        entity.DeletedAt = DateTimeOffset.UtcNow;
        Update(entity);
    }
}
