using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Login;

public sealed class LoginCommandHandler(IUnitOfWork unitOfWork, IPasswordHasher passwordHasher, IJwtTokenService jwtTokenService)
    : IRequestHandler<LoginCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        var user = await userRepository.FirstOrDefaultAsync(new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));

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
