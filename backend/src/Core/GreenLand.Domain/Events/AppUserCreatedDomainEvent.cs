using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class AppUserCreatedDomainEvent(Guid appUserId) : IDomainEvent
{
    public Guid AppUserId { get; } = appUserId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
