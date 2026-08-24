namespace GreenLand.Application.Features.Hr.Fppe.DTOs;

public sealed record FppeEvaluationDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string Reason,
    Guid? RelatedPrivilegeRequestId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid ReviewerId,
    string ReviewerName,
    int? RequiredCases,
    int CasesReviewed,
    string? Results,
    string? Conditions,
    string Status,
    string FinalDecision,
    DateTimeOffset CreatedAt);
