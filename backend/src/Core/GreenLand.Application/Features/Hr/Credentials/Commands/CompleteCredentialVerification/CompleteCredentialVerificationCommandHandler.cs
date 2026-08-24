using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CompleteCredentialVerification;

/// <summary>Completes one PSV attempt and cascades the result onto the parent <see cref="Credential"/> in the same transaction (spec §23: "Verified/Failed → Reviewer Approval" -- the reviewer completing this step *is* the approval).</summary>
public sealed class CompleteCredentialVerificationCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteCredentialVerificationCommand, Result>
{
    public async Task<Result> Handle(CompleteCredentialVerificationCommand request, CancellationToken cancellationToken)
    {
        var verificationRepository = unitOfWork.Repository<CredentialVerification>();

        var verification = await verificationRepository.GetByIdAsync(request.CredentialVerificationId, cancellationToken);

        if (verification is null)
            return Result.Failure(Error.NotFound("CredentialVerification.NotFound", $"Verification '{request.CredentialVerificationId}' was not found."));

        if (verification.Status is not (PsvStatus.Requested or PsvStatus.InProgress))
            return Result.Failure(Error.Conflict("CredentialVerification.AlreadyCompleted", "This verification has already been completed."));

        var now = dateTimeProvider.UtcNow;
        verification.Complete(request.VerificationResult, request.EvidenceNotes, now);
        verificationRepository.Update(verification);

        var credentialRepository = unitOfWork.Repository<Credential>();
        var credential = await credentialRepository.GetByIdAsync(verification.CredentialId, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{verification.CredentialId}' was not found."));

        if (request.VerificationResult == PsvStatus.Verified)
        {
            credential.MarkVerified(
                currentUser.Username ?? "system", now, verification.VerificationMethod, verification.VerificationSource, request.IsPrimarySourceVerified);
        }
        else
        {
            credential.MarkRejected();
        }

        credentialRepository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
