namespace GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;

public sealed record PayrollBankBatchDto(
    Guid Id, Guid PayrollRunId, string PayrollRunNumber, string BatchNumber, Guid FacilityBankAccountId, string? BankName, string Status, DateTimeOffset GeneratedAt);

public sealed record PayrollBankPaymentLineDto(
    Guid Id,
    Guid PayrollBankBatchId,
    Guid EmployeeId,
    string EmployeeName,
    decimal Amount,
    string? BankAccountNumberSnapshot,
    string Status,
    string? RejectionReason);
