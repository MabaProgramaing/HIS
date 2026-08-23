using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RevokeAllSessions;

public sealed class RevokeAllSessionsCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<RevokeAllSessionsCommand, Result>
{
    public async Task<Result> Handle(RevokeAllSessionsCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        var sessionRepository = unitOfWork.Repository<Session>();

        var sessionIds = await dbContext.Sessions
            .Where(s => s.AppUserId == userId && s.Status == SessionStatus.Active)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        foreach (var sessionId in sessionIds)
        {
            var session = await sessionRepository.GetByIdAsync(sessionId, cancellationToken);

            if (session is null)
                continue;

            session.Revoke(SessionRevokedBy.User, "Signed out of all sessions.");
            sessionRepository.Update(session);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.SessionRevokedAll, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"revokedCount\":{sessionIds.Count}}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
