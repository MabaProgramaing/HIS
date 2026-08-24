using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.RevokeCredential;

public sealed class RevokeCredentialCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RevokeCredentialCommand, Result>
{
    public async Task<Result> Handle(RevokeCredentialCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();
        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status is CredentialVerificationStatus.Revoked)
            return Result.Failure(Error.Conflict("Credential.AlreadyRevoked", "This credential is already revoked."));

        credential.Revoke();
        repository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
