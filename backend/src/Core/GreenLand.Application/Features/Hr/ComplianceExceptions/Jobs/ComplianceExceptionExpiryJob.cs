using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) implementing spec §209's
/// automatic expiry path: every <see cref="ComplianceExceptionStatus.Active"/> exception past its
/// <see cref="ComplianceException.ExpirationDate"/> is flipped to <see cref="ComplianceExceptionStatus.Expired"/>
/// via <see cref="ComplianceException.MarkExpired"/> -- the same guard-then-fail domain method an admin
/// would otherwise have no way to invoke on a schedule.</summary>
public sealed class ComplianceExceptionExpiryJob(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ILogger<ComplianceExceptionExpiryJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

            var expired = await dbContext.ComplianceExceptions
                .Where(c => c.Status == ComplianceExceptionStatus.Active && c.ExpirationDate < today)
                .ToListAsync(cancellationToken);

            if (expired.Count == 0)
                return;

            foreach (var exception in expired)
                exception.MarkExpired();

            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("ComplianceExceptionExpiryJob marked {Count} compliance exception(s) expired.", expired.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ComplianceExceptionExpiryJob failed.");
        }
    }
}
