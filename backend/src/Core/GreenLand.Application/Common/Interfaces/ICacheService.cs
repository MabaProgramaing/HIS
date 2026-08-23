namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Distributed cache abstraction. Invalidation is tied to domain events via handlers
/// in the Infrastructure layer, not scattered manual RemoveAsync calls from feature code.
/// </summary>
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default);
}
