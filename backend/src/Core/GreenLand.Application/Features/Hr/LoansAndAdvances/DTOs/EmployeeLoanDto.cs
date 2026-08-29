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

public sealed record LoanLedgerEntryDto(
    Guid Id,
    Guid LoanId,
    string EntryType,
    decimal Amount,
    DateOnly EffectiveDate,
    string? ReferenceType,
    Guid? ReferenceId,
    string? Notes,
    DateTimeOffset CreatedAt);
