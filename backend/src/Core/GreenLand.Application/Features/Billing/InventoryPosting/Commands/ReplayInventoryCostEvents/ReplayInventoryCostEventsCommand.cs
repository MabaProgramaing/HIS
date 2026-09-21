using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.InventoryPosting.Commands.ReplayInventoryCostEvents;

/// <param name="Examined">Unposted events looked at this run.</param>
/// <param name="Posted">Now booked to the ledger.</param>
/// <param name="StillSkipped">Still cannot be booked -- typically an account is unmapped or no fiscal period is
/// open for the event's date.</param>
/// <param name="NotReplayable">Left alone because the event predates its transaction type being recorded.</param>
public sealed record ReplayInventoryCostEventsResult(int Examined, int Posted, int StillSkipped, int NotReplayable);

public sealed record ReplayInventoryCostEventsCommand(int MaxEvents = 200)
    : ICommand<Result<ReplayInventoryCostEventsResult>>, IRequirePermission
{
    public string PermissionCode => "billing:inventory-posting:write";
}
