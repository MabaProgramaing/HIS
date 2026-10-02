using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PeriodClosing.DTOs;

public sealed record PeriodClosingChecklistItemDto(
    Guid Id,
    PeriodClosingTaskType TaskType,
    int SortOrder,
    bool IsCompleted,
    DateTimeOffset? CompletedAt,
    string? CompletedBy,
    string? Notes);

public sealed record PeriodClosingChecklistDto(
    Guid Id, Guid FiscalPeriodId, bool IsFullyComplete, IReadOnlyList<PeriodClosingChecklistItemDto> Items);
