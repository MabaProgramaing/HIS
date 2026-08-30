namespace GreenLand.Application.Features.Emr.DischargeSummaries.DTOs;

/// <summary>A discharge summary started but not finalised, with patient identity (spec §58).</summary>
public sealed record DraftDischargeSummaryWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string? FinalDiagnosis,
    Guid PreparedBy,
    string? PreparedByName,
    DateTimeOffset PreparedAt);
