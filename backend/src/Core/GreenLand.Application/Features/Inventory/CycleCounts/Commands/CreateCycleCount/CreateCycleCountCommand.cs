using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;

/// <summary>
/// ItemIds is optional: when omitted (or empty), the count defaults to every item with a non-zero
/// on-hand balance in the warehouse at creation time -- the convenience default for "count
/// everything currently on the shelves". Passing an explicit list counts only those items,
/// regardless of their current balance (including zero, so a suspected-missing item can still be
/// verified).
/// </summary>
public sealed record CreateCycleCountCommand(
    Guid WarehouseId,
    DateOnly ScheduledDate,
    string? Notes,
    IReadOnlyList<Guid>? ItemIds) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:cycle-counts:write";

    public string EntityName => "CycleCount";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}
