using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.JournalEntries.DTOs;

public sealed record JournalEntryLineDto(
    Guid Id,
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string? Description,
    string CurrencyCode,
    decimal ExchangeRate,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal BaseCurrencyDebitAmount,
    decimal BaseCurrencyCreditAmount,
    Guid? CostCenterId,
    string? CostCenterCode,
    Guid? ProfitCenterId,
    string? ProfitCenterCode,
    Guid? CompanyId,
    string? CompanyCode,
    Guid? BranchId,
    string? BranchCode,
    Guid? DepartmentId,
    string? DepartmentCode,
    Guid? ProjectId,
    string? ProjectCode,
    Guid? BusinessUnitId,
    string? BusinessUnitCode,
    Guid? EmployeeId,
    string? EmployeeCode,
    Guid? SalesChannelId,
    string? SalesChannelCode,
    Guid? RegionId,
    string? RegionCode,
    Guid? ContractId,
    string? ContractCode,
    Guid? CustomDimensionId,
    string? CustomDimensionCode);

public sealed record JournalEntryDto(
    Guid Id,
    string Number,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    JournalEntryStatus Status,
    string? SourceType,
    Guid? SourceId,
    Guid? ReversalOfJournalEntryId,
    Guid? ReversedByJournalEntryId,
    DateTimeOffset? PostedAt,
    IReadOnlyList<JournalEntryLineDto> Lines);

public sealed record JournalEntrySummaryDto(
    Guid Id,
    string Number,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    JournalEntryStatus Status,
    decimal TotalDebit,
    decimal TotalCredit);
