namespace GreenLand.Application.Features.Emr.Adt.DTOs;

public sealed record WardDto(Guid Id, string Code, string NameEn, string? NameAr, bool IsActive, string CareLevel = "General");

public sealed record RoomDto(Guid Id, Guid WardId, string Code, string? NameEn, bool IsActive);

public sealed record BedDto(Guid Id, Guid RoomId, string Code, string Status, bool IsActive);

/// <summary>A free bed with its full location path, for the admission/transfer pickers.</summary>
public sealed record AvailableBedDto(
    Guid BedId, string BedCode, Guid RoomId, string RoomCode, Guid WardId, string WardCode, string WardNameEn,
    string? WardNameAr = null);

public sealed record AdmissionDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    string AdmissionType,
    string Source,
    Guid AdmittingProviderId,
    Guid ResponsibleProviderId,
    Guid? AdmittingDiagnosisId,
    string? AdmittingDiagnosisText,
    Guid WardId,
    Guid RoomId,
    Guid BedId,
    string WardNameEn,
    string RoomCode,
    string BedCode,
    DateTimeOffset AdmittedAt,
    string Status,
    DateTimeOffset? PlannedDischargeAt,
    DateTimeOffset? DischargedAt,
    string? DischargeDisposition,
    string? CancellationReason);

public sealed record AdmissionTransferDto(
    Guid Id,
    Guid AdmissionId,
    string TransferType,
    Guid? FromWardId,
    Guid? FromRoomId,
    Guid? FromBedId,
    Guid? ToWardId,
    Guid? ToRoomId,
    Guid? ToBedId,
    Guid? FromProviderId,
    Guid? ToProviderId,
    Guid? ReasonItemId,
    string? Reason,
    Guid TransferredBy,
    DateTimeOffset TransferredAt);
