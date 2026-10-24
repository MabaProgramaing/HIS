using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class OutcomeMeasureRecordedDomainEvent(Guid outcomeMeasureId, Guid patientId, string instrument, decimal total, Guid? encounterId)
    : IDomainEvent
{
    public Guid OutcomeMeasureId { get; } = outcomeMeasureId;

    public Guid PatientId { get; } = patientId;

    public string Instrument { get; } = instrument;

    public decimal Total { get; } = total;

    public Guid? EncounterId { get; } = encounterId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
