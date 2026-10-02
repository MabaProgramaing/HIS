using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.CreateWebhookSubscription;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.PruneWebhookDeliveries;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.RequeueWebhookDelivery;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.RotateWebhookSecret;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.SendTestWebhook;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.SetWebhookSubscriptionActive;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.UpdateWebhookSubscription;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookDeliveries;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookEventTypes;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookSubscriptions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Integrations;

/// <summary>
/// Where client applications are told about Billing events (spec §98). Like the applications themselves, only
/// reachable by a signed-in person: an API key can never manage webhooks.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/integrations/webhooks")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class WebhooksController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListWebhookSubscriptionsQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("event-types")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> EventTypes(CancellationToken cancellationToken) =>
        (await sender.Send(new ListWebhookEventTypesQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}/deliveries")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Deliveries(Guid id, [FromQuery] int limit = 50, CancellationToken cancellationToken = default) =>
        (await sender.Send(new ListWebhookDeliveriesQuery(id, limit), cancellationToken)).ToActionResult(this);

    /// <summary>Creates a webhook. The signing secret is in this response and nowhere else, ever again.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateWebhookSubscriptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new UpdateWebhookSubscriptionCommand(id, request.Url, request.Description, request.EventTypes), cancellationToken))
        .ToActionResult(this);

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetWebhookSubscriptionActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    /// <summary>Replaces the signing secret. The new one is in this response and nowhere else, ever again.</summary>
    [HttpPost("{id:guid}/rotate-secret")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RotateSecret(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RotateWebhookSecretCommand(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/test")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Test(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new SendTestWebhookCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/deliveries/{deliveryId:guid}/requeue")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Requeue(Guid id, Guid deliveryId, CancellationToken cancellationToken) =>
        (await sender.Send(new RequeueWebhookDeliveryCommand(id, deliveryId), cancellationToken)).ToActionResult(this);

    /// <summary>Runs the delivery-history cleanup now instead of waiting for the daily run.</summary>
    [HttpPost("deliveries/prune")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> PruneDeliveries(CancellationToken cancellationToken) =>
        (await sender.Send(new PruneWebhookDeliveriesCommand(), cancellationToken)).ToActionResult(this);

    public sealed record UpdateRequest(string Url, string? Description, IReadOnlyList<string> EventTypes);

    public sealed record SetActiveRequest(bool IsActive);
}
