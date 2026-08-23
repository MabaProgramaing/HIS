using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Logout;

/// <summary>Idempotent: revoking an already-revoked or unknown token still reports success.</summary>
public sealed class LogoutCommandHandler(IUnitOfWork unitOfWork, IJwtTokenService jwtTokenService, IAuditService auditService)
    : IRequestHandler<LogoutCommand, Result>
{
    public async Task<Result> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var tokenRepository = unitOfWork.Repository<RefreshToken>();
        var tokenHash = jwtTokenService.HashRefreshToken(request.RefreshToken);

        var existingToken = await tokenRepository.FirstOrDefaultAsync(new RefreshTokenByHashSpec(tokenHash), cancellationToken);

        if (existingToken is { RevokedAt: null })
        {
            existingToken.Revoke();
            tokenRepository.Update(existingToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.Logout, AuditResults.Success, actorUserId: existingToken.AppUserId, cancellationToken: cancellationToken);
        }

        return Result.Success();
    }
}
