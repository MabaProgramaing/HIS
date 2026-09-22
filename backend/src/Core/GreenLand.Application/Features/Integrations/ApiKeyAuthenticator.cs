using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations;

public sealed record ApiKeyAuthenticationResult(
    bool Succeeded, Guid ClientApplicationId, string ApplicationName, IReadOnlyList<string> Scopes, int? RateLimitPerMinute = null)
{
    public static ApiKeyAuthenticationResult Failed { get; } = new(false, Guid.Empty, string.Empty, []);
}

/// <summary>Decides whether a presented API key is good, and what the holder may do (spec §99).</summary>
public interface IApiKeyAuthenticator
{
    Task<ApiKeyAuthenticationResult> AuthenticateAsync(string? presentedKey, string? ipAddress, CancellationToken cancellationToken);
}

/// <summary>
/// Kept out of the ASP.NET handler so the rules -- and the audit trail they leave -- can be tested against a
/// real database. The handler only turns a result into claims.
///
/// A failure never says why to the caller (one uniform "invalid key"), so a guesser learns nothing about which
/// part was wrong; the reason goes to the audit trail instead, throttled to one entry per key per minute so
/// guessing cannot flood it.
/// </summary>
public sealed class ApiKeyAuthenticator(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider) : IApiKeyAuthenticator
{
    /// <summary>Recording a use on every request would turn each read into a write.</summary>
    public static readonly TimeSpan UseRecordingInterval = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan FailureAuditInterval = TimeSpan.FromMinutes(1);

    public async Task<ApiKeyAuthenticationResult> AuthenticateAsync(
        string? presentedKey, string? ipAddress, CancellationToken cancellationToken)
    {
        // Not shaped like one of ours: nothing to look up and nothing worth auditing.
        if (!ApiKeyGenerator.TryReadPrefix(presentedKey, out var prefix))
            return ApiKeyAuthenticationResult.Failed;

        var key = await dbContext.ApiKeys.FirstOrDefaultAsync(k => k.KeyPrefix == prefix, cancellationToken);

        if (key is null)
            return ApiKeyAuthenticationResult.Failed;

        var now = dateTimeProvider.UtcNow;

        if (!ApiKeyGenerator.Matches(presentedKey!, key.KeyHash))
        {
            await AuditFailureAsync(key, "wrong secret for a known key", now, ipAddress, cancellationToken);
            return ApiKeyAuthenticationResult.Failed;
        }

        var application = await dbContext.ClientApplications.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == key.ClientApplicationId, cancellationToken);

        if (application is null || !application.IsActive || !key.IsUsable(now))
        {
            var why = key.IsRevoked ? "key revoked" : application is null || !application.IsActive ? "application deactivated" : "key expired";
            await AuditFailureAsync(key, why, now, ipAddress, cancellationToken);
            return ApiKeyAuthenticationResult.Failed;
        }

        // A stolen key is useless from anywhere but where the application is known to call from.
        if (!application.AllowsAddress(ipAddress))
        {
            await AuditFailureAsync(key, "source address not allowed", now, ipAddress, cancellationToken);
            return ApiKeyAuthenticationResult.Failed;
        }

        if (key.LastUsedAt is null || now - key.LastUsedAt > UseRecordingInterval)
        {
            key.RecordUse(now);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        // Re-checked here as well as when granted: a scope written straight into the database must still
        // not be able to carry a person-only permission.
        var scopes = application.Scopes.Where(IntegrationScopes.IsGrantable).ToList();

        return new ApiKeyAuthenticationResult(true, application.Id, application.Name, scopes, application.RateLimitPerMinute);
    }

    private async Task AuditFailureAsync(
        ApiKey key, string reason, DateTimeOffset now, string? ipAddress, CancellationToken cancellationToken)
    {
        var recent = (await dbContext.IntegrationAuditEntries.AsNoTracking()
                .Where(e => e.ApiKeyId == key.Id && e.Event == IntegrationAuditEvent.AuthenticationFailed)
                .ToListAsync(cancellationToken))
            .Any(e => now - e.OccurredAt < FailureAuditInterval);

        if (recent)
            return;

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.AuthenticationFailed, $"Key {key.KeyPrefix} rejected: {reason}", now,
            key.ClientApplicationId, key.Id, ipAddress: ipAddress));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
