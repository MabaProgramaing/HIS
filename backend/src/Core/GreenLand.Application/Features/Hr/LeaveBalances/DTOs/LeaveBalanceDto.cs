namespace GreenLand.Application.Features.Hr.LeaveBalances.DTOs;

public sealed record LeaveBalanceDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string? LeaveTypeArabicName,
    int PolicyYear,
    decimal OpeningBalance,
    decimal AccruedToDate,
    decimal AdjustedToDate,
    decimal ReservedToDate,
    decimal ConsumedToDate,
    decimal ExpiredToDate,
    decimal EncashedToDate,
    decimal RemainingBalance);

public sealed record LeaveLedgerEntryDto(
    Guid Id,
    Guid EmployeeId,
    Guid LeaveTypeId,
    int PolicyYear,
    string EntryType,
    decimal Amount,
    DateOnly EffectiveDate,
    string? ReferenceType,
    Guid? ReferenceId,
    string? Notes,
    DateTimeOffset CreatedAt);
