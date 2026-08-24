namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

public sealed record DisciplinaryCaseDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string ReportedBy,
    DateOnly IncidentDate,
    string Description,
    string Severity,
    Guid? InvestigatorId,
    string? InvestigatorName,
    string Status,
    DateOnly? HearingDate,
    string? HearingNotes,
    string? DecisionSummary,
    DateOnly? DecisionDate,
    DateTimeOffset? ClosedAt,
    string? ClosureNotes,
    DateTimeOffset CreatedAt);
