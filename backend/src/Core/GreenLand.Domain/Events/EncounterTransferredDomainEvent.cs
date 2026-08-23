using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class EncounterTransferredDomainEvent(
    Guid encounterId,
    Guid patientId,
    string? fromDepartment,
    string? toDepartment,
    string? fromLocation,
    string? toLocation,
    string reason,
    DateTimeOffset transferredAt) : IDomainEvent
{
    public Guid EncounterId { get; } = encounterId;

    public Guid PatientId { get; } = patientId;

    public string? FromDepartment { get; } = fromDepartment;

    public string? ToDepartment { get; } = toDepartment;

    public string? FromLocation { get; } = fromLocation;

    public string? ToLocation { get; } = toLocation;

    public string Reason { get; } = reason;

    public DateTimeOffset TransferredAt { get; } = transferredAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
