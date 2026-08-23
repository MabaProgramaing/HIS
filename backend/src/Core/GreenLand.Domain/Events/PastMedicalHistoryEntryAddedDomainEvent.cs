using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PastMedicalHistoryEntryAddedDomainEvent(Guid entryId, Guid patientId, string condition) : IDomainEvent
{
    public Guid EntryId { get; } = entryId;

    public Guid PatientId { get; } = patientId;

    public string Condition { get; } = condition;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
