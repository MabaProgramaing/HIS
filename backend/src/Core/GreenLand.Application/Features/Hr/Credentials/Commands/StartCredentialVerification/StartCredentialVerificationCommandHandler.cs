using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.StartCredentialVerification;

public sealed class StartCredentialVerificationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<StartCredentialVerificationCommand, Result>
{
    public async Task<Result> Handle(StartCredentialVerificationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CredentialVerification>();

        var verification = await repository.GetByIdAsync(request.CredentialVerificationId, cancellationToken);

        if (verification is null)
            return Result.Failure(Error.NotFound("CredentialVerification.NotFound", $"Verification '{request.CredentialVerificationId}' was not found."));

        if (verification.Status != PsvStatus.Requested)
            return Result.Failure(Error.Conflict("CredentialVerification.NotRequested", "Only a requested verification can be started."));

        verification.StartVerification(request.Method, request.Source);

        repository.Update(verification);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
