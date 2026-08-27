namespace GreenLand.Application.Features.Emr.Patients.DTOs;

/// <summary>
/// The clinical context the patient banner keeps visible on every chart screen (Master EMR Spec
/// §7): where the patient is right now, what they are allergic to, and what safety follow-ups are
/// outstanding. Deliberately separate from <see cref="PatientDto"/> -- demographics change rarely
/// and are already audited on chart open, while this context is re-read as the chart is worked in.
/// </summary>
public sealed record PatientChartContextDto(
    Guid PatientId,
    PatientChartEncounterDto? CurrentEncounter,
    PatientChartAdmissionDto? CurrentAdmission,
    IReadOnlyList<PatientChartAllergyDto> ActiveAllergies,
    int ActiveAlertCount,
    int CriticalAlertCount,
    int UnacknowledgedCriticalResultCount,
    bool IsolationRequired,
    string? IsolationReason,
    int? LatestTriageAcuity);

public sealed record PatientChartEncounterDto(
    Guid Id,
    string EncounterType,
    string Status,
    DateTimeOffset StartedAt,
    string Facility,
    string? Department,
    string? Location,
    string Reason,
    Guid? ProviderId,
    string? ProviderName);

public sealed record PatientChartAdmissionDto(
    Guid Id,
    string Status,
    string AdmissionType,
    string WardName,
    string RoomCode,
    string BedCode,
    DateTimeOffset AdmittedAt,
    DateTimeOffset? PlannedDischargeAt,
    Guid ResponsibleProviderId,
    string? ResponsibleProviderName,
    string? AdmittingDiagnosis);

public sealed record PatientChartAllergyDto(
    Guid Id,
    string Allergen,
    string Category,
    string Severity,
    string Criticality,
    string ReactionDescription);
