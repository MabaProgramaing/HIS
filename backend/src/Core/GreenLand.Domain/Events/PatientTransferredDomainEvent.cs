using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PatientTransferredDomainEvent(Guid admissionId, Guid patientId, AdmissionTransferType transferType) : IDomainEvent
{
    public Guid AdmissionId { get; } = admissionId;

    public Guid PatientId { get; } = patientId;

    public AdmissionTransferType TransferType { get; } = transferType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
