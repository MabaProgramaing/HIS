using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;

public sealed class CompletePasskeyRegistrationCommandHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    ICacheService cacheService,
    IWebAuthnService webAuthnService,
    IAuditService auditService)
    : IRequestHandler<CompletePasskeyRegistrationCommand, Result>
{
    public async Task<Result> Handle(CompletePasskeyRegistrationCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var cacheKey = CacheKeys.PasskeyRegistration(userId);
        var optionsJson = await cacheService.GetAsync<string>(cacheKey, cancellationToken);

        if (optionsJson is null)
        {
            return Result.Failure(Error.Unauthorized(
                "WebAuthn.InvalidChallenge", "The passkey registration request has expired. Please try again."));
        }

        WebAuthnRegistrationResult result;

        try
        {
            result = await webAuthnService.CompleteRegistrationAsync(optionsJson, request.AttestationResponseJson, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("WebAuthn.VerificationFailed", ex.Message));
        }

        await cacheService.RemoveAsync(cacheKey, cancellationToken);

        var credential = WebAuthnCredential.Create(userId, result.CredentialId, result.PublicKey, result.SignCount, request.Nickname);
        await unitOfWork.Repository<WebAuthnCredential>().AddAsync(credential, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.PasskeyRegistered, AuditResults.Success,
            actorUserId: userId, actorUsername: currentUser.Username,
            metadata: $"{{\"nickname\":\"{credential.Nickname}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
