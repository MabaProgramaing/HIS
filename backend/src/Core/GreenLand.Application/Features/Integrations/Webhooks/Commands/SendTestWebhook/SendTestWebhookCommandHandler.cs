using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.SendTestWebhook;

public sealed class SendTestWebhookCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider, WebhookSigner signer)
    : IRequestHandler<SendTestWebhookCommand, Result>
{
    public async Task<Result> Handle(SendTestWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!signer.IsConfigured)
            return Result.Failure(WebhookRules.NotConfigured);

        var subscription = await dbContext.WebhookSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (subscription is null)
            return Result.Failure(Error.NotFound("Webhook.NotFound", "The webhook was not found."));

        if (!subscription.IsActive)
            return Result.Failure(Error.Conflict("Webhook.Inactive", "Switch the webhook on before sending a test."));

        var now = dateTimeProvider.UtcNow;
        var eventId = Guid.CreateVersion7();
        var body = WebhookDispatcher.BuildBody(
            eventId, WebhookEventTypes.Ping, now, new Dictionary<string, string> { ["message"] = "This is a test delivery." });

        dbContext.WebhookDeliveries.Add(WebhookDelivery.Queue(subscription.Id, eventId, WebhookEventTypes.Ping, body, now));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
