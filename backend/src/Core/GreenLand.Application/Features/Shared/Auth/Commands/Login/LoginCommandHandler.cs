using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Login;

public sealed class LoginCommandHandler(
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    ILogger<LoginCommandHandler> logger)
    : IRequestHandler<LoginCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (user is null || !user.IsActive)
            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));

        if (user.IsLockedOut)
        {
            logger.LogWarning("Login blocked for user {UserId}: account locked until {LockedUntil}", user.Id, user.LockedUntil);
            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.AccountLocked", "Too many failed attempts. Try again later."));
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.RegisterFailedLoginAttempt();
            userRepository.Update(user);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (user.IsLockedOut)
                logger.LogWarning("Account locked for user {UserId} after {Attempts} failed attempts", user.Id, user.FailedLoginAttempts);

            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        user.RegisterSuccessfulLogin();
        userRepository.Update(user);

        var permissions = user.ModuleAccess.Select(m => $"module:{m}").ToList();
        var accessToken = jwtTokenService.GenerateAccessToken(user, permissions);
        var rawRefreshToken = jwtTokenService.GenerateRefreshToken();
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        var refreshToken = RefreshToken.Create(
            user.Id,
            jwtTokenService.HashRefreshToken(rawRefreshToken),
            refreshTokenExpiresAt,
            request.IpAddress);

        await unitOfWork.Repository<RefreshToken>().AddAsync(refreshToken, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new AuthTokensDto(
            user.Id,
            user.Username,
            user.ModuleAccess,
            accessToken.Token,
            accessToken.ExpiresAt,
            rawRefreshToken,
            refreshTokenExpiresAt));
    }
}
