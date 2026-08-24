namespace GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;

public sealed record ShiftSwapRequestDto(
    Guid Id,
    string Type,
    Guid RequesterEmployeeId,
    string RequesterEmployeeName,
    Guid RequesterEntryId,
    DateOnly RequesterEntryDate,
    string RequesterShiftName,
    Guid TargetEmployeeId,
    string TargetEmployeeName,
    Guid? TargetEntryId,
    DateOnly? TargetEntryDate,
    string? TargetShiftName,
    string? Reason,
    string Status,
    Guid? DecidedByEmployeeId,
    string? DecidedByEmployeeName,
    string? DecisionComments,
    DateTimeOffset? DecidedAt,
    DateTimeOffset CreatedAt);
