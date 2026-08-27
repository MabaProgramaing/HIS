using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Append-only ADT movement history row (spec §8 "retain complete history").</summary>
public sealed class AdmissionTransfer : AuditableEntity
{
    public Guid AdmissionId { get; private set; }

    public Guid PatientId { get; private set; }

    public AdmissionTransferType TransferType { get; private set; }

    public Guid? FromWardId { get; private set; }

    public Guid? FromRoomId { get; private set; }

    public Guid? FromBedId { get; private set; }

    public Guid? ToWardId { get; private set; }

    public Guid? ToRoomId { get; private set; }

    public Guid? ToBedId { get; private set; }

    public Guid? FromProviderId { get; private set; }

    public Guid? ToProviderId { get; private set; }

    /// <summary>Coded transfer reason ("reason-transfer" catalog, policy §16); <see cref="Reason"/> keeps the text snapshot.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Reason { get; private set; }

    public Guid TransferredBy { get; private set; }

    public DateTimeOffset TransferredAt { get; private set; }

    private AdmissionTransfer()
    {
    }

    public static AdmissionTransfer Create(
        Guid admissionId,
        Guid patientId,
        AdmissionTransferType transferType,
        Guid transferredBy,
        DateTimeOffset transferredAt,
        Guid? fromWardId = null,
        Guid? fromRoomId = null,
        Guid? fromBedId = null,
        Guid? toWardId = null,
        Guid? toRoomId = null,
        Guid? toBedId = null,
        Guid? fromProviderId = null,
        Guid? toProviderId = null,
        Guid? reasonItemId = null,
        string? reason = null)
    {
        if (admissionId == Guid.Empty)
            throw new ArgumentException("Admission is required.", nameof(admissionId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (transferredBy == Guid.Empty)
            throw new ArgumentException("The transferring user is required.", nameof(transferredBy));

        return new AdmissionTransfer
        {
            AdmissionId = admissionId,
            PatientId = patientId,
            TransferType = transferType,
            FromWardId = fromWardId,
            FromRoomId = fromRoomId,
            FromBedId = fromBedId,
            ToWardId = toWardId,
            ToRoomId = toRoomId,
            ToBedId = toBedId,
            FromProviderId = fromProviderId,
            ToProviderId = toProviderId,
            ReasonItemId = reasonItemId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            TransferredBy = transferredBy,
            TransferredAt = transferredAt,
        };
    }
}
