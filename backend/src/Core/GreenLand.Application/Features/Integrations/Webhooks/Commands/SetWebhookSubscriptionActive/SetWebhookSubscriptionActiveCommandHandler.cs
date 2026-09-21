using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.SetWebhookSubscriptionActive;

public sealed class SetWebhookSubscriptionActiveCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SetWebhookSubscriptionActiveCommand, Result>
{
    public async Task<Result> Handle(SetWebhookSubscriptionActiveCommand request, CancellationToken cancellationToken)
    {
        var subscription = await dbContext.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (subscription is null)
            return Result.Failure(Error.NotFound("Webhook.NotFound", "The webhook was not found."));

        if (request.IsActive)
            subscription.Reactivate();
        else
            subscription.Deactivate();

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            request.IsActive ? IntegrationAuditEvent.WebhookReactivated : IntegrationAuditEvent.WebhookDeactivated,
            $"Webhook to {subscription.Url} {(request.IsActive ? "reactivated" : "deactivated")}",
            dateTimeProvider.UtcNow, subscription.ClientApplicationId, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
