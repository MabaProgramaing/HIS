namespace GreenLand.Application.Features.Hr.Probation.DTOs;

public sealed record ProbationRecordDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    Guid? ContractId,
    DateOnly StartDate,
    int PeriodMonths,
    DateOnly CurrentEndDate,
    int ExtensionCount,
    string Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ProbationReviewDto> Reviews);
