using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PregnancyRecordCreatedDomainEvent(Guid pregnancyRecordId, Guid patientId, DateOnly estimatedDueDate) : IDomainEvent
{
    public Guid PregnancyRecordId { get; } = pregnancyRecordId;

    public Guid PatientId { get; } = patientId;

    public DateOnly EstimatedDueDate { get; } = estimatedDueDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
