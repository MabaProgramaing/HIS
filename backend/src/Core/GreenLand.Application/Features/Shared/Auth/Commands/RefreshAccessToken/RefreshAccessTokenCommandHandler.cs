using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;

public sealed class RefreshAccessTokenCommandHandler(IUnitOfWork unitOfWork, IJwtTokenService jwtTokenService)
    : IRequestHandler<RefreshAccessTokenCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(RefreshAccessTokenCommand request, CancellationToken cancellationToken)
    {
        var tokenRepository = unitOfWork.Repository<RefreshToken>();
        var tokenHash = jwtTokenService.HashRefreshToken(request.RefreshToken);

        var existingToken = await tokenRepository.FirstOrDefaultAsync(new RefreshTokenByHashSpec(tokenHash), cancellationToken);

        if (existingToken is null || !existingToken.IsActive)
            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid or has expired."));

        var user = await unitOfWork.Repository<AppUser>().GetByIdAsync(existingToken.AppUserId, cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid or has expired."));

        var permissions = user.ModuleAccess.Select(m => $"module:{m}").ToList();
        var accessToken = jwtTokenService.GenerateAccessToken(user, permissions);
        var rawNewRefreshToken = jwtTokenService.GenerateRefreshToken();
        var newTokenHash = jwtTokenService.HashRefreshToken(rawNewRefreshToken);
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        existingToken.Revoke(newTokenHash);
        tokenRepository.Update(existingToken);

        var newRefreshToken = RefreshToken.Create(user.Id, newTokenHash, refreshTokenExpiresAt, request.IpAddress);
        await tokenRepository.AddAsync(newRefreshToken, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new AuthTokensDto(
            user.Id,
            user.Username,
            user.ModuleAccess,
            accessToken.Token,
            accessToken.ExpiresAt,
            rawNewRefreshToken,
            refreshTokenExpiresAt));
    }
}
