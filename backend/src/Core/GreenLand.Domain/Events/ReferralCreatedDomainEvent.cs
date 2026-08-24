using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ReferralCreatedDomainEvent(Guid referralId, Guid patientId, string specialty, OrderPriority urgency) : IDomainEvent
{
    public Guid ReferralId { get; } = referralId;

    public Guid PatientId { get; } = patientId;

    public string Specialty { get; } = specialty;

    public OrderPriority Urgency { get; } = urgency;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
