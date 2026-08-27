namespace GreenLand.Application.Features.Emr.Adt.DTOs;

/// <summary>
/// One occupied bed on the ward board (Master EMR Spec §45): who is in it, since when, under whom,
/// and what is outstanding.
/// </summary>
public sealed record InpatientCensusItemDto(
    Guid AdmissionId,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    DateOnly DateOfBirth,
    string BiologicalSex,
    Guid WardId,
    string WardName,
    string RoomCode,
    string BedCode,
    string AdmissionType,
    string? AdmittingDiagnosis,
    DateTimeOffset AdmittedAt,
    DateTimeOffset? PlannedDischargeAt,
    Guid ResponsibleProviderId,
    string? ResponsibleProviderName,
    int ActiveAlertCount,
    int CriticalAlertCount,
    int UnacknowledgedCriticalResultCount,
    int ActiveAllergyCount,
    bool IsVip);
