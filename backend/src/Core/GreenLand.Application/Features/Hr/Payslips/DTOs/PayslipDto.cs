namespace GreenLand.Application.Features.Hr.Payslips.DTOs;

public sealed record PayslipDto(
    Guid Id,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeName,
    Guid PositionId,
    decimal BaseSalarySnapshot,
    string? Currency,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal TotalEmployerContributions,
    decimal NetPay,
    decimal YtdGrossEarnings,
    decimal YtdTotalDeductions,
    decimal YtdNetPay,
    string Status,
    string? VoidReason,
    string? ReverseReason);

public sealed record PayslipLineDto(
    Guid Id,
    Guid PayslipId,
    Guid? PayrollComponentId,
    string ComponentCodeSnapshot,
    string ComponentNameSnapshot,
    string ComponentType,
    decimal Amount);
