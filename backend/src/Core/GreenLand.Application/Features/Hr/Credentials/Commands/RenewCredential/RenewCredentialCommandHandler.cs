using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.RenewCredential;

/// <summary>Mirrors ReviseContractCommandHandler's version/supersede pattern (spec §22 "Renewal Status") -- the prior verified row stays authoritative until the renewal is itself verified.</summary>
public sealed class RenewCredentialCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RenewCredentialCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RenewCredentialCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();

        var priorCredential = await repository.GetByIdAsync(request.CredentialId, cancellationToken);

        if (priorCredential is null)
            return Result.Failure<Guid>(Error.NotFound("Credential.NotFound", $"Credential '{request.CredentialId}' was not found."));

        if (!priorCredential.IsCurrentVersion)
            return Result.Failure<Guid>(Error.Conflict("Credential.NotCurrentVersion", "Only the current version of a credential can be renewed."));

        if (priorCredential.Status is not (CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring or CredentialVerificationStatus.Expired))
            return Result.Failure<Guid>(Error.Conflict("Credential.CannotRenew", "Only a verified, expiring, or expired credential can be renewed."));

        var renewedCredential = Credential.Create(
            priorCredential.EmployeeId, priorCredential.Category, request.CredentialNumber, request.IssuingAuthority,
            request.IssuingCountry, request.IssueDate, request.ExpiryDate, request.Notes, request.Restrictions,
            priorCredential.Version + 1, priorCredential.Id);

        await repository.AddAsync(renewedCredential, cancellationToken);

        priorCredential.MarkSuperseded();
        repository.Update(priorCredential);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(renewedCredential.Id);
    }
}
