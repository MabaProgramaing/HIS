using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.PruneWebhookDeliveries;

public sealed class PruneWebhookDeliveriesCommandHandler(WebhookDeliveryCleaner cleaner)
    : IRequestHandler<PruneWebhookDeliveriesCommand, Result<WebhookCleanupResult>>
{
    public async Task<Result<WebhookCleanupResult>> Handle(PruneWebhookDeliveriesCommand request, CancellationToken cancellationToken) =>
        Result.Success(await cleaner.RunAsync(cancellationToken));
}
