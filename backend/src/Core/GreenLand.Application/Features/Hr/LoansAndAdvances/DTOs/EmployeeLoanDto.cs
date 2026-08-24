namespace GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;

public sealed record EmployeeLoanDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string LoanType,
    decimal Principal,
    decimal? InterestRate,
    int NumberOfInstallments,
    decimal TotalRepayable,
    decimal MonthlyInstallment,
    DateOnly StartDate,
    decimal Balance,
    string Status,
    string? Reason,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? DisbursedAt,
    string? RejectionReason,
    string? CancellationReason,
    DateTimeOffset CreatedAt);
