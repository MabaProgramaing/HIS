using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class SurgeryCaseCompletedDomainEvent(Guid surgeryCaseId, Guid patientId, string procedureName) : IDomainEvent
{
    public Guid SurgeryCaseId { get; } = surgeryCaseId;

    public Guid PatientId { get; } = patientId;

    public string ProcedureName { get; } = procedureName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
