using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.InventoryPosting.Commands.ReplayInventoryCostEvents;

/// <summary>
/// Books inventory cost events that were skipped because bookkeeping was not yet configured -- accounts
/// unmapped, currency or rate missing, no fiscal period open -- once finance has caught up. Nothing
/// re-delivers such an event on its own: its outbox row is already Published, so the dispatcher never
/// sweeps it again, and it would otherwise stay missing from the ledger for good.
///
/// Each event goes through the very handler that would have booked it live, so it is subject to the
/// same rules, and the inbox record that handler writes makes a replay safe to repeat: an event
/// booked once is never booked twice, however many times this runs.
/// </summary>
public sealed class ReplayInventoryCostEventsCommandHandler(
    IApplicationDbContext dbContext,
    ISender sender,
    IInboxGuard inboxGuard,
    ILogger<InventoryCostToJournalHandler> bridgeLogger)
    : IRequestHandler<ReplayInventoryCostEventsCommand, Result<ReplayInventoryCostEventsResult>>
{
    public async Task<Result<ReplayInventoryCostEventsResult>> Handle(
        ReplayInventoryCostEventsCommand request, CancellationToken cancellationToken)
    {
        var unposted = await UnpostedInventoryCostEvents.LoadAsync(dbContext, request.MaxEvents, cancellationToken);

        var bridge = new InventoryCostToJournalHandler(dbContext, sender, inboxGuard, bridgeLogger);

        int posted = 0, stillSkipped = 0, notReplayable = 0;

        foreach (var message in unposted)
        {
            var integrationEvent = UnpostedInventoryCostEvents.ToIntegrationEvent(message);

            if (!InventoryCostToJournalHandler.CarriesEnoughToClassify(integrationEvent))
            {
                notReplayable++;
                continue;
            }

            await bridge.Handle(new IntegrationEventNotification(integrationEvent), cancellationToken);

            if (await inboxGuard.AlreadyProcessedAsync(
                    message.EventId.ToString(), InventoryCostToJournalHandler.InboxSource, cancellationToken))
                posted++;
            else
                stillSkipped++;
        }

        return Result.Success(new ReplayInventoryCostEventsResult(unposted.Count, posted, stillSkipped, notReplayable));
    }
}
