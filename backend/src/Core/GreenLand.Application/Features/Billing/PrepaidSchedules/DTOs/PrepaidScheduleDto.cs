namespace GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;

public sealed record PrepaidScheduleLineDto(
    Guid Id,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    decimal Amount,
    bool Recognized,
    Guid? JournalEntryId);

public sealed record PrepaidScheduleDto(
    Guid Id,
    string Number,
    string Type,
    Guid PrepaidAccountId,
    string PrepaidAccountCode,
    string PrepaidAccountName,
    Guid RecognitionAccountId,
    string RecognitionAccountCode,
    string RecognitionAccountName,
    string? Description,
    decimal TotalAmount,
    IReadOnlyList<PrepaidScheduleLineDto> Lines,
    Guid? CompanyId = null);

public sealed record PrepaidScheduleSummaryDto(
    Guid Id,
    string Number,
    string Type,
    string? Description,
    decimal TotalAmount,
    int LineCount,
    int RecognizedLineCount,
    Guid? CompanyId = null);
