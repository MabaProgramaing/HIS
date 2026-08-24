namespace GreenLand.Application.Features.Hr.Probation.DTOs;

public sealed record ProbationRecordSummaryDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    DateOnly StartDate,
    int PeriodMonths,
    DateOnly CurrentEndDate,
    int ExtensionCount,
    string Status,
    DateTimeOffset CreatedAt);
