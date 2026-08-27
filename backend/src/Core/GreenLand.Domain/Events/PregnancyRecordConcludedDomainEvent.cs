using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PregnancyRecordConcludedDomainEvent(Guid pregnancyRecordId, Guid patientId, PregnancyStatus status, string? outcome) : IDomainEvent
{
    public Guid PregnancyRecordId { get; } = pregnancyRecordId;

    public Guid PatientId { get; } = patientId;

    public PregnancyStatus Status { get; } = status;

    public string? Outcome { get; } = outcome;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
