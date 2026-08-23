using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;

public sealed class RefreshAccessTokenCommandHandler(
    IUnitOfWork unitOfWork,
    IJwtTokenService jwtTokenService,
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

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(existingToken.AppUserId, includeRoles: true), cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure<AuthTokensDto>(InvalidTokenError);

        var accessToken = jwtTokenService.GenerateAccessToken(user, user.EffectivePermissionCodes);
        var rawNewRefreshToken = jwtTokenService.GenerateRefreshToken();
        var newTokenHash = jwtTokenService.HashRefreshToken(rawNewRefreshToken);
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        existingToken.Revoke(newTokenHash);
        tokenRepository.Update(existingToken);

        var newRefreshToken = RefreshToken.Create(user.Id, newTokenHash, refreshTokenExpiresAt, request.IpAddress, existingToken.FamilyId);
        await tokenRepository.AddAsync(newRefreshToken, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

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
