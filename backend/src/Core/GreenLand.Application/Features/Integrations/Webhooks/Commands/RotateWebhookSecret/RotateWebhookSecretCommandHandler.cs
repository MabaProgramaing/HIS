using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.RotateWebhookSecret;

public sealed class RotateWebhookSecretCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider,
    WebhookSigner signer)
    : IRequestHandler<RotateWebhookSecretCommand, Result<RotatedWebhookSecretDto>>
{
    public async Task<Result<RotatedWebhookSecretDto>> Handle(RotateWebhookSecretCommand request, CancellationToken cancellationToken)
    {
        if (!signer.IsConfigured)
            return Result.Failure<RotatedWebhookSecretDto>(WebhookRules.NotConfigured);

        var subscription = await dbContext.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (subscription is null)
            return Result.Failure<RotatedWebhookSecretDto>(Error.NotFound("Webhook.NotFound", "The webhook was not found."));

        // There is no grace window as there is for an API key: the receiver has to be given the new secret and switch
        // over, and until it does its checks fail -- which is the point when a secret is believed to have leaked.
        subscription.RotateSecret();

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.WebhookSecretRotated,
            $"Signing secret of the webhook to {subscription.Url} rotated to version {subscription.SecretVersion}",
            dateTimeProvider.UtcNow, subscription.ClientApplicationId, actor: currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new RotatedWebhookSecretDto(subscription.SecretVersion, signer.DeriveSecret(subscription.Id, subscription.SecretVersion)));
    }
}
