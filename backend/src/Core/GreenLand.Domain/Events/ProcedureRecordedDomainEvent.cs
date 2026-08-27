using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ProcedureRecordedDomainEvent(Guid procedureRecordId, Guid patientId, string procedureName) : IDomainEvent
{
    public Guid ProcedureRecordId { get; } = procedureRecordId;

    public Guid PatientId { get; } = patientId;

    public string ProcedureName { get; } = procedureName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
