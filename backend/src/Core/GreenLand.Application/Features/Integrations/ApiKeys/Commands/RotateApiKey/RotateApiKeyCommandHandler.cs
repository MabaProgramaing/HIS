using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;

public sealed class RotateApiKeyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RotateApiKeyCommand, Result<IssuedApiKeyDto>>
{
    public async Task<Result<IssuedApiKeyDto>> Handle(RotateApiKeyCommand request, CancellationToken cancellationToken)
    {
        var old = await dbContext.ApiKeys
            .FirstOrDefaultAsync(k => k.Id == request.KeyId && k.ClientApplicationId == request.ClientApplicationId, cancellationToken);

        if (old is null)
            return Result.Failure<IssuedApiKeyDto>(Error.NotFound("ApiKey.NotFound", "The key was not found for that application."));

        var application = await dbContext.ClientApplications.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.ClientApplicationId, cancellationToken);

        if (application is null || !application.IsActive)
            return Result.Failure<IssuedApiKeyDto>(Error.Conflict("ClientApplication.Inactive", "Keys cannot be rotated for a deactivated application."));

        var now = dateTimeProvider.UtcNow;

        if (!old.IsUsable(now))
            return Result.Failure<IssuedApiKeyDto>(Error.Conflict("ApiKey.NotUsable", "Only a live key can be rotated; this one is revoked or expired."));

        var issued = ApiKeyGenerator.Generate();

        // The replacement inherits nothing but the label: it starts a fresh lifetime, while the old key is
        // only ever shortened, never extended.
        var replacement = ApiKey.Issue(application.Id, issued.Prefix, issued.Hash, old.Label, now, expiresAt: null);
        old.ExpireNoLaterThan(now.AddHours(request.GraceHours));

        dbContext.ApiKeys.Add(replacement);
        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.KeyRotated,
            $"Rotated key {old.KeyPrefix} -> {issued.Prefix} for '{application.Name}'; the old key stays valid for {request.GraceHours}h",
            now, application.Id, replacement.Id, currentUser.Username));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new IssuedApiKeyDto(replacement.Id, issued.Prefix, issued.FullKey, null));
    }
}
