using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Commands.VerifyDocument;

public sealed class VerifyDocumentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VerifyDocumentCommand, Result>
{
    public async Task<Result> Handle(VerifyDocumentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ClinicalDocument>();
        var document = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (document is null)
            return Result.Failure(Error.NotFound("ClinicalDocument.NotFound", $"Document '{request.Id}' was not found."));

        try
        {
            document.Verify(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("ClinicalDocument.InvalidStatus", ex.Message));
        }

        repository.Update(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
