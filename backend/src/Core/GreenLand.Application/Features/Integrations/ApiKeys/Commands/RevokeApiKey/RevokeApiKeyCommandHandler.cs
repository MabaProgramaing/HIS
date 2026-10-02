using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.RevokeApiKey;

public sealed class RevokeApiKeyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RevokeApiKeyCommand, Result>
{
    public async Task<Result> Handle(RevokeApiKeyCommand request, CancellationToken cancellationToken)
    {
        var key = await dbContext.ApiKeys
            .FirstOrDefaultAsync(k => k.Id == request.KeyId && k.ClientApplicationId == request.ClientApplicationId, cancellationToken);

        if (key is null)
            return Result.Failure(Error.NotFound("ApiKey.NotFound", "The key was not found for that application."));

        if (key.IsRevoked)
            return Result.Failure(Error.Conflict("ApiKey.AlreadyRevoked", "The key has already been revoked."));

        var now = dateTimeProvider.UtcNow;
        var by = currentUser.Username ?? "unknown";

        key.Revoke(request.Reason, by, now);

        dbContext.IntegrationAuditEntries.Add(IntegrationAuditEntry.Record(
            IntegrationAuditEvent.KeyRevoked, $"Revoked key {key.KeyPrefix}: {request.Reason.Trim()}",
            now, key.ClientApplicationId, key.Id, by));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
