using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.SuspendCredential;

public sealed class SuspendCredentialCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SuspendCredentialCommand, Result>
{
    public async Task<Result> Handle(SuspendCredentialCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();
        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status != CredentialVerificationStatus.Verified)
            return Result.Failure(Error.Conflict("Credential.NotVerified", "Only a verified credential can be suspended."));

        credential.Suspend();
        repository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
