using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.MarkCredentialExpired;

public sealed class MarkCredentialExpiredCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<MarkCredentialExpiredCommand, Result>
{
    public async Task<Result> Handle(MarkCredentialExpiredCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();
        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status is not (CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring))
            return Result.Failure(Error.Conflict("Credential.CannotMarkExpired", "Only a verified or expiring credential can be marked expired."));

        credential.MarkExpired();
        repository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
