using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PayrollFinalizedDomainEvent(
    Guid payrollRunId, Guid? facilityId, DateOnly payPeriodStart, DateOnly payPeriodEnd, DateTimeOffset finalizedAt) : IDomainEvent
{
    public Guid PayrollRunId { get; } = payrollRunId;

    public Guid? FacilityId { get; } = facilityId;

    public DateOnly PayPeriodStart { get; } = payPeriodStart;

    public DateOnly PayPeriodEnd { get; } = payPeriodEnd;

    public DateTimeOffset FinalizedAt { get; } = finalizedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
