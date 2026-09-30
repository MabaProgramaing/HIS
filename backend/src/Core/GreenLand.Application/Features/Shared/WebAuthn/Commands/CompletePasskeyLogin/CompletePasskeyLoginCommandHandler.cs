using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.WebAuthn.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;

public sealed class CompletePasskeyLoginCommandHandler(
    IUnitOfWork unitOfWork,
    ICacheService cacheService,
    IWebAuthnService webAuthnService,
    IAuthTokenIssuer authTokenIssuer,
    IAuditService auditService)
    : IRequestHandler<CompletePasskeyLoginCommand, Result<AuthTokensDto>>
{
    private static readonly Error InvalidChallengeError = Error.Unauthorized(
        "WebAuthn.InvalidChallenge", "The passkey login request is invalid or has expired. Please try again.");

    public async Task<Result<AuthTokensDto>> Handle(CompletePasskeyLoginCommand request, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.PasskeyLogin(request.ChallengeToken);
        var challenge = await cacheService.GetAsync<PasskeyLoginChallenge>(cacheKey, cancellationToken);

        if (challenge is null)
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        // The validator has already asked WebAuthnResponseReader whether this payload is readable, so the
        // failure branch here is unreachable through the pipeline (HIS-184). It stays because a direct
        // Handle() call bypasses validation, and because "unreachable" is a property of today's wiring
        // rather than of this method -- but it is no longer the ONLY thing standing between a malformed
        // body and a 500, which is what it was when it was a catch around a private parse.
        if (!WebAuthnResponseReader.TryReadAssertion(request.AssertionResponseJson, out var credentialId, out _))
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        var credentialRepository = unitOfWork.Repository<WebAuthnCredential>();

        var credential = await credentialRepository.FirstOrDefaultAsync(
            new WebAuthnCredentialByCredentialIdSpec(credentialId, tracked: true), cancellationToken);

        if (credential is null || credential.AppUserId != challenge.UserId)
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(challenge.UserId, includeRoles: true), cancellationToken);

        if (user is null || !user.IsActive || user.IsLockedOut)
            return Result.Failure<AuthTokensDto>(InvalidChallengeError);

        WebAuthnAssertionResult result;

        try
        {
            result = await webAuthnService.CompleteAssertionAsync(
                challenge.OptionsJson, request.AssertionResponseJson, credential.PublicKey, credential.SignCount, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            await auditService.RecordAsync(
                AuditEventTypes.PasskeyLoginFailed, AuditResults.Failure,
                actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

            return Result.Failure<AuthTokensDto>(InvalidChallengeError);
        }

        await cacheService.RemoveAsync(cacheKey, cancellationToken);

        credential.UpdateSignCount(result.SignCount);
        credentialRepository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var tokens = await authTokenIssuer.IssueNewSessionAsync(
            user, new NewSessionContext(request.IpAddress, request.UserAgent, "passkey", MfaCompleted: true), cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.PasskeyLoginSucceeded, AuditResults.Success,
            actorUserId: user.Id, actorUsername: user.Username, ipAddress: request.IpAddress, cancellationToken: cancellationToken);

        return Result.Success(tokens);
    }

    // ExtractCredentialId lived here until HIS-184. It pulled the credential id out with plain
    // System.Text.Json rather than deserializing the Fido2 response type -- which is still the right
    // instinct, and WebAuthnResponseReader keeps it, for the same reason: that type and its verification
    // stay behind IWebAuthnService so the Application layer never references Fido2NetLib. What moved is
    // WHERE it lives, so the validator and the handler read the payload with one piece of code instead of
    // the validator checking .NotEmpty() and the handler finding out.
}
