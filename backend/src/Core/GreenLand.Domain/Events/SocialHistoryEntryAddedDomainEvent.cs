using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class SocialHistoryEntryAddedDomainEvent(Guid entryId, Guid patientId, SocialHistoryCategory category) : IDomainEvent
{
    public Guid EntryId { get; } = entryId;

    public Guid PatientId { get; } = patientId;

    public SocialHistoryCategory Category { get; } = category;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
