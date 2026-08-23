using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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

        var sessionRepository = unitOfWork.Repository<Session>();
        var session = await sessionRepository.GetByIdAsync(request.SessionId, cancellationToken);

        if (session is null || session.AppUserId != userId)
            return Result.Failure(Error.NotFound("Session.NotFound", "This session was not found."));

        session.Revoke(SessionRevokedBy.User, "User signed out this session.");
        sessionRepository.Update(session);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.SessionRevoked, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"sessionId\":\"{session.Id}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
