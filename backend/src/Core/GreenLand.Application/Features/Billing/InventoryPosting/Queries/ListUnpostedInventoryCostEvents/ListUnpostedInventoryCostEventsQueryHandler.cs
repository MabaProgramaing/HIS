using System.Globalization;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Billing.InventoryPosting.Queries.ListUnpostedInventoryCostEvents;

public sealed class ListUnpostedInventoryCostEventsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListUnpostedInventoryCostEventsQuery, Result<UnpostedInventoryCostEventsDto>>
{
    public async Task<Result<UnpostedInventoryCostEventsDto>> Handle(
        ListUnpostedInventoryCostEventsQuery request, CancellationToken cancellationToken)
    {
        var unposted = await UnpostedInventoryCostEvents.LoadAsync(dbContext, int.MaxValue, cancellationToken);

        var rows = unposted
            .Select(m => (Message: m, Event: UnpostedInventoryCostEvents.ToIntegrationEvent(m)))
            .Select(x => new UnpostedInventoryCostEventDto(
                x.Message.EventId,
                x.Message.OccurredAt,
                x.Event.Payload.GetValueOrDefault("direction", "?"),
                x.Event.Payload.GetValueOrDefault("transactionType"),
                x.Event.Payload.GetValueOrDefault("reasonCode"),
                Read(x.Event.Payload, "quantity"),
                Read(x.Event.Payload, "unitCost"),
                InventoryCostToJournalHandler.CarriesEnoughToClassify(x.Event)))
            .ToList();

        var limit = Math.Clamp(request.Limit, 1, 500);

        return Result.Success(new UnpostedInventoryCostEventsDto(
            rows.Count, rows.Count(r => r.Replayable), rows.Take(limit).ToList()));
    }

    private static decimal Read(IReadOnlyDictionary<string, string> payload, string key) =>
        payload.TryGetValue(key, out var text)
        && decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0m;
}
