using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ReferralStatusChangedDomainEvent(Guid referralId, Guid patientId, ReferralStatus previousStatus, ReferralStatus newStatus, string? outcome)
    : IDomainEvent
{
    public Guid ReferralId { get; } = referralId;

    public Guid PatientId { get; } = patientId;

    public ReferralStatus PreviousStatus { get; } = previousStatus;

    public ReferralStatus NewStatus { get; } = newStatus;

    public string? Outcome { get; } = outcome;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
