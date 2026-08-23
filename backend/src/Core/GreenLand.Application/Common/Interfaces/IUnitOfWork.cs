using GreenLand.Application.Common.Models;
using GreenLand.Domain.Common;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>Coordinates repositories and commits changes within one transaction. Used exclusively by command handlers.</summary>
public interface IUnitOfWork
{
    IGenericRepository<T> Repository<T>() where T : AuditableEntity;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> inside a DB transaction under the provider's execution
    /// strategy (so it composes with EnableRetryOnFailure), committing on a successful Result and
    /// rolling back on a failed Result or a thrown exception.
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
        where TResult : Result;
}
