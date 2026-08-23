using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.Login;

public sealed class LoginCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IAuditService auditService,
    ILogger<LoginCommandHandler> logger)
    : IRequestHandler<LoginCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        // Deliberately NOT including Roles here: this same instance goes through Update() below for
        // lockout bookkeeping, and EF's Update() on a detached graph with an eager-loaded many-to-many
        // collection tries to re-insert the existing join rows (duplicate-key crash). Permissions are
        // fetched separately as a plain projection instead — see below.
        var user = await userRepository.FirstOrDefaultAsync(new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (user is null || !user.IsActive)
        {
            await auditService.RecordAsync(
                AuditEventTypes.LoginFailed, AuditResults.Failure,
                actorUsername: request.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        if (user.IsLockedOut)
        {
            logger.LogWarning("Login blocked for user {UserId}: account locked until {LockedUntil}", user.Id, user.LockedUntil);

            await auditService.RecordAsync(
                AuditEventTypes.AccountLocked, AuditResults.Failure,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.AccountLocked", "Too many failed attempts. Try again later."));
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.RegisterFailedLoginAttempt();
            userRepository.Update(user);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.LoginFailed, AuditResults.Failure,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            if (user.IsLockedOut)
            {
                logger.LogWarning("Account locked for user {UserId} after {Attempts} failed attempts", user.Id, user.FailedLoginAttempts);

                await auditService.RecordAsync(
                    AuditEventTypes.AccountLocked, AuditResults.Failure,
                    actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress,
                    metadata: $"{{\"failedAttempts\":{user.FailedLoginAttempts}}}", cancellationToken: cancellationToken);
            }

            return Result.Failure<AuthTokensDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        user.RegisterSuccessfulLogin();
        userRepository.Update(user);

        var permissionCodes = await dbContext.AppUsers
            .AsNoTracking()
            .Where(u => u.Id == user.Id)
            .SelectMany(u => u.Roles)
            .SelectMany(r => r.Permissions)
            .Select(p => p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var moduleAccess = AppUser.ExtractModuleCodes(permissionCodes);
        var accessToken = jwtTokenService.GenerateAccessToken(user, permissionCodes);
        var rawRefreshToken = jwtTokenService.GenerateRefreshToken();
        var refreshTokenExpiresAt = DateTimeOffset.UtcNow.Add(jwtTokenService.RefreshTokenLifetime);

        var refreshToken = RefreshToken.Create(
            user.Id,
            jwtTokenService.HashRefreshToken(rawRefreshToken),
            refreshTokenExpiresAt,
            request.IpAddress);

        await unitOfWork.Repository<RefreshToken>().AddAsync(refreshToken, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.LoginSucceeded, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

        return Result.Success(new AuthTokensDto(
            user.Id,
            user.Username,
            moduleAccess,
            accessToken.Token,
            accessToken.ExpiresAt,
            rawRefreshToken,
            refreshTokenExpiresAt));
    }
}
