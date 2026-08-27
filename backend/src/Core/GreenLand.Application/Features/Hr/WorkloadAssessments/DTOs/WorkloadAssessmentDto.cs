namespace GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;

public sealed record WorkloadAssessmentDto(
    Guid Id,
    Guid OrgUnitId,
    string OrgUnitName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal? PatientVolume,
    decimal? BedOccupancy,
    decimal? Admissions,
    decimal? ErVisits,
    decimal? Surgeries,
    decimal? Procedures,
    decimal? LabTests,
    decimal? ImagingStudies,
    decimal? NursingHours,
    decimal? PatientAcuityScore,
    decimal? ServiceDemandIndex,
    string? Notes,
    DateTimeOffset CreatedAt);
