using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeOtherSessions;

public sealed class RevokeOtherSessionsCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<RevokeOtherSessionsCommand, Result>
{
    public async Task<Result> Handle(RevokeOtherSessionsCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        if (currentUser.SessionId is not { } currentSessionId)
            return Result.Failure(Error.Failure("Session.Unknown", "Your current session could not be identified. Please sign in again."));

        var sessionRepository = unitOfWork.Repository<Session>();

        var otherSessionIds = await dbContext.Sessions
            .Where(s => s.AppUserId == userId && s.Status == SessionStatus.Active && s.Id != currentSessionId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        foreach (var sessionId in otherSessionIds)
        {
            var session = await sessionRepository.GetByIdAsync(sessionId, cancellationToken);

            if (session is null)
                continue;

            session.Revoke(SessionRevokedBy.User, "Signed out from another active session.");
            sessionRepository.Update(session);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.SessionRevokedOthers, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"revokedCount\":{otherSessionIds.Count},\"currentSessionId\":\"{currentSessionId}\"}}",
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
