using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class ConsultationRequestedDomainEvent(Guid consultationId, Guid patientId, string requestedSpecialty, string clinicalQuestion) : IDomainEvent
{
    public Guid ConsultationId { get; } = consultationId;

    public Guid PatientId { get; } = patientId;

    public string RequestedSpecialty { get; } = requestedSpecialty;

    public string ClinicalQuestion { get; } = clinicalQuestion;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
