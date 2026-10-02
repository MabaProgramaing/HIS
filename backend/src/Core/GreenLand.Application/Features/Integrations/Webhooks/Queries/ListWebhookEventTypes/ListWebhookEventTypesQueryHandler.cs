using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookEventTypes;

public sealed class ListWebhookEventTypesQueryHandler
    : IRequestHandler<ListWebhookEventTypesQuery, Result<IReadOnlyList<WebhookEventTypeDto>>>
{
    public Task<Result<IReadOnlyList<WebhookEventTypeDto>>> Handle(ListWebhookEventTypesQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<WebhookEventTypeDto>>(
            WebhookEventTypes.All.Select(d => new WebhookEventTypeDto(d.Type, d.Description, d.RequiredScope)).ToList()));
}
