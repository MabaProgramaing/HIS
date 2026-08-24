using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ConsultationStatusChangedDomainEvent(
    Guid consultationId, Guid patientId, ConsultationStatus previousStatus, ConsultationStatus newStatus, string? response)
    : IDomainEvent
{
    public Guid ConsultationId { get; } = consultationId;

    public Guid PatientId { get; } = patientId;

    public ConsultationStatus PreviousStatus { get; } = previousStatus;

    public ConsultationStatus NewStatus { get; } = newStatus;

    public string? Response { get; } = response;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
