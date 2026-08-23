namespace GreenLand.Application.Features.Emr.PathologyReports.DTOs;

public sealed record PathologyReportAmendmentDto(Guid Id, string AmendedText, string Reason, Guid AmendedBy, DateTimeOffset AmendedAt);

public sealed record PathologyReportDto(
    Guid Id,
    Guid PatientId,
    Guid? ClinicalOrderId,
    string SpecimenDescription,
    DateTimeOffset? CollectedAt,
    string? GrossDescription,
    string? MicroscopicDescription,
    string? Diagnosis,
    string? FinalInterpretation,
    Guid? PathologistId,
    string Status,
    DateTimeOffset? ReportedAt,
    IReadOnlyList<PathologyReportAmendmentDto> Amendments);

public sealed record PathologyReportSummaryDto(
    Guid Id, Guid PatientId, string SpecimenDescription, string? Diagnosis, string Status, DateTimeOffset? ReportedAt, DateTimeOffset CreatedAt);
