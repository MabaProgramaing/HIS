using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.ReinstateCredential;

public sealed class ReinstateCredentialCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReinstateCredentialCommand, Result>
{
    public async Task<Result> Handle(ReinstateCredentialCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();
        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status != CredentialVerificationStatus.Suspended)
            return Result.Failure(Error.Conflict("Credential.NotSuspended", "Only a suspended credential can be reinstated."));

        credential.Reinstate();
        repository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
