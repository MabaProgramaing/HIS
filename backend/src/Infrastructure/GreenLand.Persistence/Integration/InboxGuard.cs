using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Integration;

/// <summary>
/// <see cref="IInboxGuard"/> over the <c>inbox.InboxMessages</c> table. Both calls run in the
/// handler's transaction so the "already processed" check and the "mark processed" write commit
/// atomically with the business effect (spec §40.2).
/// </summary>
public sealed class InboxGuard(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider) : IInboxGuard
{
    public Task<bool> AlreadyProcessedAsync(string messageId, string source, CancellationToken cancellationToken = default) =>
        dbContext.InboxMessages.AsNoTracking()
            .AnyAsync(m => m.MessageId == messageId && m.Source == source, cancellationToken);

    public Task MarkProcessedAsync(
        string messageId, string source, string messageType, string? resultHash = null, CancellationToken cancellationToken = default)
    {
        var now = dateTimeProvider.UtcNow;
        dbContext.InboxMessages.Add(InboxMessage.Create(messageId, source, messageType, now, now, resultHash));
        return Task.CompletedTask;
    }
}
