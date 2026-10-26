using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class OutcomeMeasureRecordedDomainEvent(Guid outcomeMeasureId, Guid patientId, string instrument, decimal? total, Guid? encounterId, int gradedItems = 0)
    : IDomainEvent
{
    public Guid OutcomeMeasureId { get; } = outcomeMeasureId;

    public Guid PatientId { get; } = patientId;

    public string Instrument { get; } = instrument;

    /// <summary>Null for a profile instrument (Modified Ashworth), which has no total.</summary>
    public decimal? Total { get; } = total;

    /// <summary>How many items were graded; what the timeline says for a profile instrument.</summary>
    public int GradedItems { get; } = gradedItems;

    public Guid? EncounterId { get; } = encounterId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
