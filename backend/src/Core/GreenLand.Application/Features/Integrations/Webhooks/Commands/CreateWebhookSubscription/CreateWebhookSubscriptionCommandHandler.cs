using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.CreateWebhookSubscription;

public sealed class CreateWebhookSubscriptionCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider,
    WebhookSigner signer, IOptions<WebhookOptions> options)
    : IRequestHandler<CreateWebhookSubscriptionCommand, Result<CreatedWebhookDto>>
{
    public async Task<Result<CreatedWebhookDto>> Handle(CreateWebhookSubscriptionCommand request, CancellationToken cancellationToken)
    {
        if (!signer.IsConfigured)
            return Result.Failure<CreatedWebhookDto>(WebhookRules.NotConfigured);

        var application = await dbContext.ClientApplications.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.ClientApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure<CreatedWebhookDto>(Error.NotFound("ClientApplication.NotFound", "The client application was not found."));

        if (!application.IsActive)
            return Result.Failure<CreatedWebhookDto>(Error.Conflict("ClientApplication.Inactive", "Webhooks cannot be added to a deactivated application."));

        if (WebhookRules.Check(application, request.Url, request.EventTypes, options.Value) is { } problem)
            return Result.Failure<CreatedWebhookDto>(problem);

        if (await WebhookRules.CountForApplicationAsync(dbContext, application.Id, cancellationToken) >= WebhookRules.MaxSubscriptionsPerApplication)
        {
            return Result.Failure<CreatedWebhookDto>(Error.Conflict(
                "Webhook.TooMany", $"An application can have at most {WebhookRules.MaxSubscriptionsPerApplication} webhooks."));
        }

        var subscription = WebhookSubscription.Create(application.Id, request.Url, request.Description, request.EventTypes);

        dbContext.WebhookSubscriptions.Add(subscription);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.WebhookCreated,
            $"Webhook to {subscription.Url} created for '{application.Name}' listening for: {subscription.EventTypeList}",
            dateTimeProvider.UtcNow, application.Id, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new CreatedWebhookDto(subscription.Id, signer.DeriveSecret(subscription.Id, subscription.SecretVersion)));
    }
}
