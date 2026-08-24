using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PatientConfidentialityChangedDomainEvent(Guid patientId, PatientConfidentialityLevel newLevel) : IDomainEvent
{
    public Guid PatientId { get; } = patientId;

    public PatientConfidentialityLevel NewLevel { get; } = newLevel;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
