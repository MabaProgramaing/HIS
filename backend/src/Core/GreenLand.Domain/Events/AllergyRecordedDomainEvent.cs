using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class AllergyRecordedDomainEvent(Guid allergyId, Guid patientId, string allergen, AllergyCriticality criticality) : IDomainEvent
{
    public Guid AllergyId { get; } = allergyId;

    public Guid PatientId { get; } = patientId;

    public string Allergen { get; } = allergen;

    public AllergyCriticality Criticality { get; } = criticality;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
