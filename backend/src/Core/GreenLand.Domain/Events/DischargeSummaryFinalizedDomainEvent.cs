using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class DischargeSummaryFinalizedDomainEvent(Guid dischargeSummaryId, Guid patientId) : IDomainEvent
{
    public Guid DischargeSummaryId { get; } = dischargeSummaryId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
