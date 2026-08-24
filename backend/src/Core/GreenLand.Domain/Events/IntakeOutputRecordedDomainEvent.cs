using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class IntakeOutputRecordedDomainEvent(Guid intakeOutputRecordId, Guid patientId, IntakeOutputType type, decimal amountMl) : IDomainEvent
{
    public Guid IntakeOutputRecordId { get; } = intakeOutputRecordId;

    public Guid PatientId { get; } = patientId;

    public IntakeOutputType Type { get; } = type;

    public decimal AmountMl { get; } = amountMl;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
