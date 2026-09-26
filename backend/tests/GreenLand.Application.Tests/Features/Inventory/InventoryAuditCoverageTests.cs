using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Features.Inventory.Common;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// Every inventory command writes an audit row (HIS-045). Before this, 62 of 186 did not: the whole
/// procurement lifecycle, the adjustment chain, cycle-count start/record/cancel and every master-data
/// edit. Approving a purchase order left no trace while receiving the stock did. The guard admits
/// three exemptions, each with its reason written down here.
/// </summary>
public class InventoryAuditCoverageTests
{
    /// <summary>
    /// Sent by a scheduler with no user: an audit row per tick would say "nobody expired stale
    /// reservations" every few minutes. Their effects reach the ledger through domain events and
    /// the outbox, and the on-demand sweep (RequestReservationExpirySweepCommand) is audited.
    ///
    /// <para>
    /// The same reasoning covers the minimum-shelf-life sweep (HIS-218), which rides the expiry sweep’s own
    /// hourly tick: nobody performs it, it writes no stock movement, and what it produces is a domain event
    /// that reaches the outbox. It is listed by name rather than exempted by interface because this list is a
    /// work queue, not a rule — and the third assertion below keeps it honest by failing if a listed command
    /// turns out not to implement ISystemDispatchedRequest after all.
    /// </para>
    /// </summary>
    private static readonly HashSet<string> SystemDispatched =
    [
        "SweepStockExpiryCommand",
        "SweepMinimumShelfLifeCommand",
        "ExpireStaleReservationsCommand",
    ];

    /// <summary>
    /// Not a user's act: a portal reader posts a batch every few seconds, and a read is an
    /// observation, never a stock movement (docs/backend/Inventory/ITEM-IDENTITY-AND-RFID.md). The
    /// reads themselves are the record; an audit row per batch would bury every real entry.
    /// </summary>
    private static readonly HashSet<string> DeviceTraffic =
    [
        "IngestRfidReadsCommand",
    ];

    [Fact]
    public void EveryInventoryCommand_IsAudited_UnlessSystemDispatched()
    {
        var commands = typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsNested: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory", StringComparison.Ordinal) == true)
            .Where(t => t.Name.EndsWith("Command", StringComparison.Ordinal))
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();

        var unaudited = commands
            .Where(t => !typeof(IAuditableAction).IsAssignableFrom(t) && !SystemDispatched.Contains(t.Name) && !DeviceTraffic.Contains(t.Name))
            .Select(t => t.Name)
            .Order()
            .ToList();

        var listedButAudited = commands
            .Where(t => (SystemDispatched.Contains(t.Name) || DeviceTraffic.Contains(t.Name)) && typeof(IAuditableAction).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        var listedButNotSystem = commands
            .Where(t => SystemDispatched.Contains(t.Name) && !typeof(ISystemDispatchedRequest).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(unaudited.Count == 0, "Inventory commands with no IAuditableAction: " + string.Join(", ", unaudited));
        Assert.True(listedButAudited.Count == 0, "Allow-listed commands that are audited after all (drop them from the list): " + string.Join(", ", listedButAudited));
        Assert.True(listedButNotSystem.Count == 0, "Allow-listed commands that are not system-dispatched: " + string.Join(", ", listedButNotSystem));
        Assert.True(commands.Count >= 180, $"expected the full set of inventory commands to be scanned, found {commands.Count}");
    }
}
