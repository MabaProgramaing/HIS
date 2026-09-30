using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.RequeueWebhookDelivery;

public sealed class RequeueWebhookDeliveryCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RequeueWebhookDeliveryCommand, Result>
{
    public async Task<Result> Handle(RequeueWebhookDeliveryCommand request, CancellationToken cancellationToken)
    {
        var delivery = await dbContext.WebhookDeliveries
            .FirstOrDefaultAsync(d => d.Id == request.DeliveryId && d.WebhookSubscriptionId == request.SubscriptionId, cancellationToken);

        if (delivery is null)
            return Result.Failure(Error.NotFound("WebhookDelivery.NotFound", "The delivery was not found for that webhook."));

        if (delivery.Status != WebhookDeliveryStatus.Failed)
            return Result.Failure(Error.Conflict("WebhookDelivery.NotFailed", "Only a failed delivery can be retried."));

        var subscription = await dbContext.WebhookSubscriptions.AsNoTracking().FirstAsync(s => s.Id == request.SubscriptionId, cancellationToken);

        if (!subscription.IsActive)
            return Result.Failure(Error.Conflict("Webhook.Inactive", "Switch the webhook on before retrying its deliveries."));

        var now = dateTimeProvider.UtcNow;
        delivery.Requeue(now);

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.WebhookDeliveryRequeued,
            $"Delivery of {delivery.EventType} ({delivery.EventId}) to {subscription.Url} queued again",
            now, subscription.ClientApplicationId, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
