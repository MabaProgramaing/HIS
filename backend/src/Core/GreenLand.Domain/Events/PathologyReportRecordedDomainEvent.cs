using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PathologyReportRecordedDomainEvent(Guid pathologyReportId, Guid patientId, string specimenDescription) : IDomainEvent
{
    public Guid PathologyReportId { get; } = pathologyReportId;

    public Guid PatientId { get; } = patientId;

    public string SpecimenDescription { get; } = specimenDescription;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
