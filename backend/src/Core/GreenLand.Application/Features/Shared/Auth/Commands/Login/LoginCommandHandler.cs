using System.Security.Cryptography;
using GreenLand.Application.Common.Constants;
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
    IAuthTokenIssuer authTokenIssuer,
    ICacheService cacheService,
    IAuditService auditService,
    ILogger<LoginCommandHandler> logger)
    : IRequestHandler<LoginCommand, Result<LoginResultDto>>
{
    private static readonly TimeSpan MfaChallengeLifetime = TimeSpan.FromMinutes(5);

    public async Task<Result<LoginResultDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userRepository = unitOfWork.Repository<AppUser>();

        // Deliberately NOT including Roles here: this same instance goes through Update() below for
        // lockout bookkeeping, and EF's Update() on a detached graph with an eager-loaded many-to-many
        // collection tries to re-insert the existing join rows (duplicate-key crash). IAuthTokenIssuer
        // fetches permissions separately as a plain projection instead.
        var user = await userRepository.FirstOrDefaultAsync(new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (user is null || !user.IsActive)
        {
            await auditService.RecordAsync(
                AuditEventTypes.LoginFailed, AuditResults.Failure,
                actorUsername: request.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Failure<LoginResultDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        if (user.IsLockedOut)
        {
            logger.LogWarning("Login blocked for user {UserId}: account locked until {LockedUntil}", user.Id, user.LockedUntil);

            await auditService.RecordAsync(
                AuditEventTypes.AccountLocked, AuditResults.Failure,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Failure<LoginResultDto>(Error.Unauthorized("Auth.AccountLocked", "Too many failed attempts. Try again later."));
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

            return Result.Failure<LoginResultDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid username or password."));
        }

        user.RegisterSuccessfulLogin();

        if (passwordHasher.NeedsRehash(user.PasswordHash))
        {
            user.ChangePassword(passwordHasher.Hash(request.Password));
        }

        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (user.IsMfaEnabled)
        {
            var challengeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await cacheService.SetAsync(CacheKeys.MfaChallenge(challengeToken), user.Id, MfaChallengeLifetime, cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.MfaChallengeIssued, AuditResults.Success,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Success(new LoginResultDto(RequiresMfa: true, MfaChallengeToken: challengeToken, Tokens: null));
        }

        var tokens = await authTokenIssuer.IssueNewSessionAsync(
            user, new NewSessionContext(request.IpAddress, request.UserAgent, "password", MfaCompleted: false), cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.LoginSucceeded, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

        return Result.Success(new LoginResultDto(RequiresMfa: false, MfaChallengeToken: null, Tokens: tokens));
    }
}
