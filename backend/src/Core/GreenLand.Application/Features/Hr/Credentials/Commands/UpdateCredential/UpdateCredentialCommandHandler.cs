using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.UpdateCredential;

public sealed class UpdateCredentialCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCredentialCommand, Result>
{
    public async Task<Result> Handle(UpdateCredentialCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Credential>();

        var credential = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (credential is null)
            return Result.Failure(Error.NotFound("Credential.NotFound", $"Credential '{request.Id}' was not found."));

        if (credential.Status != CredentialVerificationStatus.Draft)
            return Result.Failure(Error.Conflict("Credential.NotDraft", "Only a draft credential's terms can be edited directly."));

        credential.UpdateDraftTerms(
            request.Category, request.CredentialNumber, request.IssuingAuthority, request.IssuingCountry,
            request.IssueDate, request.ExpiryDate, request.Notes, request.Restrictions);

        repository.Update(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
