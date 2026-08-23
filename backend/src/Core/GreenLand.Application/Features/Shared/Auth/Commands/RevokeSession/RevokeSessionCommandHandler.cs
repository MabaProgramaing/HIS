using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeSession;

public sealed class RevokeSessionCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<RevokeSessionCommand, Result>
{
    public async Task<Result> Handle(RevokeSessionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        var tokenRepository = unitOfWork.Repository<RefreshToken>();

        var familyTokens = await tokenRepository.ListAsync(new ActiveRefreshTokensByFamilySpec(request.FamilyId), cancellationToken);

        // Every token in a family belongs to the same AppUserId (set once at RefreshToken.Create) --
        // checking the first is enough to confirm this family is the caller's own, not another user's.
        if (familyTokens.Count == 0 || familyTokens[0].AppUserId != userId)
            return Result.Failure(Error.NotFound("Session.NotFound", "This session was not found."));

        foreach (var token in familyTokens)
        {
            token.Revoke();
            tokenRepository.Update(token);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.SessionRevoked, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"familyId\":\"{request.FamilyId}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
