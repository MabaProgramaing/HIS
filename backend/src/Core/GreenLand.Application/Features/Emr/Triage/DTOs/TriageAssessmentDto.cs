namespace GreenLand.Application.Features.Emr.Triage.DTOs;

public sealed record TriageAssessmentDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    int AcuityLevel,
    Guid? PresentingComplaintItemId,
    string PresentingComplaint,
    int? PainScore,
    Guid? ConsciousnessLevelItemId,
    string? ConsciousnessLevel,
    string? ImmediateRisks,
    bool IsolationRequired,
    string? IsolationReason,
    Guid? VitalSignsId,
    Guid TriagedBy,
    DateTimeOffset TriagedAt);
