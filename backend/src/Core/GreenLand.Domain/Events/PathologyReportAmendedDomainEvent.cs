using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PathologyReportAmendedDomainEvent(Guid pathologyReportId, Guid patientId) : IDomainEvent
{
    public Guid PathologyReportId { get; } = pathologyReportId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
