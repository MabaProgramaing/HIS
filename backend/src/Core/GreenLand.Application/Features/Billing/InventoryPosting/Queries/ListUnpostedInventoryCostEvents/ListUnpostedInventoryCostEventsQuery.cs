using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.InventoryPosting.Queries.ListUnpostedInventoryCostEvents;

/// <param name="Replayable">False for an event raised before its transaction type was carried: replaying it
/// would have to guess whether it was consumption, and a wrong guess misstates the ledger.</param>
public sealed record UnpostedInventoryCostEventDto(
    Guid EventId, DateTimeOffset OccurredAt, string Direction, string? TransactionType, string? ReasonCode,
    decimal Quantity, decimal UnitCost, bool Replayable);

public sealed record UnpostedInventoryCostEventsDto(
    int Total, int Replayable, IReadOnlyList<UnpostedInventoryCostEventDto> Events);

public sealed record ListUnpostedInventoryCostEventsQuery(int Limit = 100)
    : IQuery<Result<UnpostedInventoryCostEventsDto>>, IRequirePermission
{
    public string PermissionCode => "billing:inventory-posting:read";
}
