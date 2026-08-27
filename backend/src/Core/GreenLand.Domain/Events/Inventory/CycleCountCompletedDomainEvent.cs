using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when a cycle count is completed and its variances are ready to become an adjustment (spec §36).</summary>
public sealed class CycleCountCompletedDomainEvent(
    Guid cycleCountId, string number, Guid warehouseId, int lineCount, int varianceLineCount)
    : IDomainEvent
{
    public Guid CycleCountId { get; } = cycleCountId;

    public string Number { get; } = number;

    public Guid WarehouseId { get; } = warehouseId;

    public int LineCount { get; } = lineCount;

    public int VarianceLineCount { get; } = varianceLineCount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
