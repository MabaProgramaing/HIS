using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class SurgeryCaseBookedDomainEvent(Guid surgeryCaseId, Guid patientId, string plannedProcedureName, DateTimeOffset scheduledFor)
    : IDomainEvent
{
    public Guid SurgeryCaseId { get; } = surgeryCaseId;

    public Guid PatientId { get; } = patientId;

    public string PlannedProcedureName { get; } = plannedProcedureName;

    public DateTimeOffset ScheduledFor { get; } = scheduledFor;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
