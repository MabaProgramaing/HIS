using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.Auth.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Auth.Commands.VerifyMfa;

public sealed class VerifyMfaCommandHandler(
    IUnitOfWork unitOfWork,
    ICacheService cacheService,
    ITotpService totpService,
    IAuthTokenIssuer authTokenIssuer,
    IAuditService auditService)
    : IRequestHandler<VerifyMfaCommand, Result<AuthTokensDto>>
{
    private static readonly Error InvalidChallengeError =
        Error.Unauthorized("Auth.InvalidMfaChallenge", "The MFA challenge is invalid or has expired. Please log in again.");

    private static readonly Error InvalidCodeError =
        Error.Unauthorized("Auth.InvalidMfaCode", "The verification code is invalid.");

    public async Task<Result<AuthTokensDto>> Handle(VerifyMfaCommand request, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.MfaChallenge(request.MfaChallengeToken);
        var userId = await cacheService.GetAsync<Guid?>(cacheKey, cancellationToken);

        if (userId is null)
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(userId.Value), cancellationToken);

        if (user is null || !user.IsActive || user.IsLockedOut || !user.IsMfaEnabled || user.TotpSecret is null)
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        if (totpService.ValidateCode(user.TotpSecret, request.Code))
        {
            await cacheService.RemoveAsync(cacheKey, cancellationToken);

            var tokens = await authTokenIssuer.IssueNewSessionAsync(
                user, new NewSessionContext(request.IpAddress, request.UserAgent, "password+totp", MfaCompleted: true), cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.MfaVerificationSucceeded, AuditResults.Success,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Success(tokens);
        }

        var matchedRecoveryCode = await TryMatchRecoveryCodeAsync(user.Id, request.Code, cancellationToken);

        if (matchedRecoveryCode is not null)
        {
            matchedRecoveryCode.MarkUsed();
            unitOfWork.Repository<MfaRecoveryCode>().Update(matchedRecoveryCode);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await cacheService.RemoveAsync(cacheKey, cancellationToken);

            var tokens = await authTokenIssuer.IssueNewSessionAsync(
                user, new NewSessionContext(request.IpAddress, request.UserAgent, "password+recovery_code", MfaCompleted: true), cancellationToken);

            await auditService.RecordAsync(
                AuditEventTypes.MfaRecoveryCodeUsed, AuditResults.Success,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Success(tokens);
        }

        await auditService.RecordAsync(
            AuditEventTypes.MfaVerificationFailed, AuditResults.Failure,
            actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

        return Result.Failure<AuthTokensDto>(InvalidCodeError);
    }

    private async Task<MfaRecoveryCode?> TryMatchRecoveryCodeAsync(Guid appUserId, string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        var codeHash = RecoveryCodeHasher.Hash(code);

        var candidates = await unitOfWork.Repository<MfaRecoveryCode>().ListAsync(
            new UnusedMfaRecoveryCodesByUserSpec(appUserId), cancellationToken);

        return candidates.FirstOrDefault(c => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(c.CodeHash), Encoding.UTF8.GetBytes(codeHash)));
    }
}
