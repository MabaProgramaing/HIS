using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;

public sealed class RefreshAccessTokenCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IJwtTokenService jwtTokenService,
    ISessionSecurityPolicy sessionSecurityPolicy,
    IAuditService auditService,
    ILogger<RefreshAccessTokenCommandHandler> logger)
    : IRequestHandler<RefreshAccessTokenCommand, Result<AuthTokensDto>>
{
    private static readonly Error InvalidTokenError =
        Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid or has expired.");

    public async Task<Result<AuthTokensDto>> Handle(RefreshAccessTokenCommand request, CancellationToken cancellationToken)
    {
        var tokenRepository = unitOfWork.Repository<RefreshToken>();
        var tokenHash = jwtTokenService.HashRefreshToken(request.RefreshToken);

        var existingToken = await tokenRepository.FirstOrDefaultAsync(new RefreshTokenByHashSpec(tokenHash), cancellationToken);

        if (existingToken is null)
            return Result.Failure<AuthTokensDto>(InvalidTokenError);

        if (existingToken.WasRotatedAway)
        {
            // A token that was already exchanged for a newer one is being presented again —
            // the old token likely leaked. Revoke the whole rotation chain, not just this token.
            logger.LogWarning(
                "Refresh token reuse detected for user {UserId}, family {FamilyId}. Revoking entire token family.",
                existingToken.AppUserId, existingToken.FamilyId);

            var familyTokens = await tokenRepository.ListAsync(
                new ActiveRefreshTokensByFamilySpec(existingToken.FamilyId), cancellationToken);

            foreach (var familyToken in familyTokens)
            {
                familyToken.Revoke();
                tokenRepository.Update(familyToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.RefreshTokenReuseDetected, AuditResults.Failure,
                actorUserId: existingToken.AppUserId, ipAddress: request.IpAddress,
                metadata: $"{{\"familyId\":\"{existingToken.FamilyId}\"}}", cancellationToken: cancellationToken);

            return Result.Failure<AuthTokensDto>(InvalidTokenError);
        }

        if (!existingToken.IsActive)
            return Result.Failure<AuthTokensDto>(InvalidTokenError);

        var sessionRepository = unitOfWork.Repository<Session>();
        var session = await sessionRepository.GetByIdAsync(existingToken.FamilyId, cancellationToken);

        if (session is null || session.Status != SessionStatus.Active)
            return Result.Failure<AuthTokensDto>(InvalidTokenError);

        var now = DateTimeOffset.UtcNow;
        var idleFor = now - session.LastSeenAtUtc;

        // A distinct rejection reason from reuse-detection above: this is routine session expiry
        // (nothing to page an operator about), not a replay/compromise signal.
        if (now > session.AbsoluteExpiresAtUtc || idleFor > sessionSecurityPolicy.IdleTimeout)
        {
            var reason = now > session.AbsoluteExpiresAtUtc ? "absolute-timeout" : "idle-timeout";
            session.Revoke(SessionRevokedBy.Timeout, reason);
            sessionRepository.Update(session);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.SessionTimedOut, AuditResults.Failure,
                actorUserId: existingToken.AppUserId, ipAddress: request.IpAddress,
                metadata: $"{{\"sessionId\":\"{session.Id}\",\"reason\":\"{reason}\"}}", cancellationToken: cancellationToken);

            return Result.Failure<AuthTokensDto>(InvalidTokenError);
        }

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(existingToken.AppUserId, includeRoles: true), cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure<AuthTokensDto>(InvalidTokenError);

        var accessToken = jwtTokenService.GenerateAccessToken(user, session.Id, user.EffectivePermissionCodes);
        var rawNewRefreshToken = jwtTokenService.GenerateRefreshToken();
        var newTokenHash = jwtTokenService.HashRefreshToken(rawNewRefreshToken);
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        existingToken.Revoke(newTokenHash);
        tokenRepository.Update(existingToken);

        var newRefreshToken = RefreshToken.Create(user.Id, newTokenHash, refreshTokenExpiresAt, request.IpAddress, existingToken.FamilyId);
        await tokenRepository.AddAsync(newRefreshToken, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Bulk update bypassing change-tracking/RowVersion on purpose: this is a high-frequency,
        // low-stakes "touch" write (unlike the revoke path above, which goes through the tracked
        // entity because a concurrency conflict there is meaningful) and must not fight concurrent
        // refresh calls for the same session with a spurious DbUpdateConcurrencyException.
        await dbContext.Sessions
            .Where(s => s.Id == session.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.LastSeenAtUtc, now)
                .SetProperty(s => s.LastClientIp, request.IpAddress ?? session.LastClientIp), cancellationToken);

        return Result.Success(new AuthTokensDto(
            user.Id,
            user.Username,
            user.ModuleAccessCodes,
            accessToken.Token,
            accessToken.ExpiresAt,
            rawNewRefreshToken,
            refreshTokenExpiresAt));
    }
}
