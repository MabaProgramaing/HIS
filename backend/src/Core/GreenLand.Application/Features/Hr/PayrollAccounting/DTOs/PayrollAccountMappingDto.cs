namespace GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;

public sealed record PayrollAccountMappingDto(
    Guid Id,
    string? ComponentType,
    Guid? PayrollComponentId,
    string? PayrollComponentName,
    Guid? CostCenterId,
    string? CostCenterName,
    string AccountCode,
    string AccountName,
    bool IsActive);

public sealed record PayrollJournalEntryDto(
    Guid Id, Guid PayrollRunId, string PayrollRunNumber, string BatchNumber, string Checksum, string Status,
    DateTimeOffset PostedAt, DateTimeOffset? ExportedAt, decimal TotalDebits, decimal TotalCredits);

public sealed record PayrollJournalLineDto(
    Guid Id,
    Guid PayrollJournalEntryId,
    string AccountCode,
    string AccountName,
    decimal DebitAmount,
    decimal CreditAmount,
    Guid? EmployeeId,
    Guid? PayrollComponentId);
