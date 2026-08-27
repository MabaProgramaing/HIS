using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class AnatomicalFindingRecordedDomainEvent(Guid findingId, Guid patientId, string findingType) : IDomainEvent
{
    public Guid FindingId { get; } = findingId;

    public Guid PatientId { get; } = patientId;

    public string FindingType { get; } = findingType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
