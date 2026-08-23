using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Common;

namespace GreenLand.Application.Common.Interfaces;

public interface IGenericRepository<T> where T : AuditableEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Bypasses the soft-delete query filter — the only sanctioned way to see deleted rows.</summary>
    Task<T?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(ISpecification<T> specification, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<T>> ListAsync(ISpecification<T> specification, CancellationToken cancellationToken = default);

    Task<PagedResult<T>> ListWithOffsetPaginationAsync(
        ISpecification<T> specification,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<T>> ListWithKeysetPaginationAsync(
        ISpecification<T> specification,
        Guid? afterId,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    void Update(T entity);

    Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
