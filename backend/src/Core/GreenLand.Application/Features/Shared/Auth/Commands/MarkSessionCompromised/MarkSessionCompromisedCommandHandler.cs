using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.MarkSessionCompromised;

/// <summary>"This wasn't me": marks the session compromised and revokes it. Deliberately does not auto-force a password reset or auto-revoke every other session as a follow-on policy -- left as a documented v1 limitation, not built now.</summary>
public sealed class MarkSessionCompromisedCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<MarkSessionCompromisedCommand, Result>
{
    public async Task<Result> Handle(MarkSessionCompromisedCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        var sessionRepository = unitOfWork.Repository<Session>();
        var session = await sessionRepository.GetByIdAsync(request.SessionId, cancellationToken);

        if (session is null || session.AppUserId != userId)
            return Result.Failure(Error.NotFound("Session.NotFound", "This session was not found."));

        session.MarkCompromised("Reported by the account owner as unrecognized (\"this wasn't me\").");
        sessionRepository.Update(session);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.SessionMarkedCompromised, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"sessionId\":\"{session.Id}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
