using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.SubmitCredentialForVerification;

/// <summary>Moves a credential to PendingVerification and opens the first Primary Source Verification attempt (spec §23).</summary>
public sealed class SubmitCredentialForVerificationCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitCredentialForVerificationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SubmitCredentialForVerificationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();

        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure<Guid>(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status != CredentialVerificationStatus.Draft)
            return Result.Failure<Guid>(Error.Conflict("Credential.NotDraft", "Only a draft credential can be submitted for verification."));

        credential.SubmitForVerification();
        repository.Update(credential);

        var verification = CredentialVerification.Create(credential.Id, currentUser.Username ?? "system", dateTimeProvider.UtcNow);
        await unitOfWork.Repository<CredentialVerification>().AddAsync(verification, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(verification.Id);
    }
}
