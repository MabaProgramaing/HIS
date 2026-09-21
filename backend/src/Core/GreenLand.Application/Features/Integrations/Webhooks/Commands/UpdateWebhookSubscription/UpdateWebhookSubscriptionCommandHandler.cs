using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.UpdateWebhookSubscription;

public sealed class UpdateWebhookSubscriptionCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider,
    IOptions<WebhookOptions> options)
    : IRequestHandler<UpdateWebhookSubscriptionCommand, Result>
{
    public async Task<Result> Handle(UpdateWebhookSubscriptionCommand request, CancellationToken cancellationToken)
    {
        var subscription = await dbContext.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (subscription is null)
            return Result.Failure(Error.NotFound("Webhook.NotFound", "The webhook was not found."));

        var application = await dbContext.ClientApplications.AsNoTracking()
            .FirstAsync(a => a.Id == subscription.ClientApplicationId, cancellationToken);

        if (WebhookRules.Check(application, request.Url, request.EventTypes, options.Value) is { } problem)
            return Result.Failure(problem);

        var before = $"{subscription.Url} [{subscription.EventTypeList}]";
        subscription.Update(request.Url, request.Description, request.EventTypes);

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.WebhookUpdated,
            $"Webhook changed from {before} to {subscription.Url} [{subscription.EventTypeList}]",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
