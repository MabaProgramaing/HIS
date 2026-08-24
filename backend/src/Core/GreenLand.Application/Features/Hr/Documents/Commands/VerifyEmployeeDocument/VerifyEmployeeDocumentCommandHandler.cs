using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Documents.Commands.VerifyEmployeeDocument;

public sealed class VerifyEmployeeDocumentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VerifyEmployeeDocumentCommand, Result>
{
    public async Task<Result> Handle(VerifyEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeDocument>();

        var document = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (document is null)
            return Result.Failure(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."));

        if (request.Status == DocumentVerificationStatus.Pending)
            return Result.Failure(Error.Validation("Document.InvalidStatus", "A document can only be moved to Verified or Rejected."));

        document.Verify(request.Status, currentUser.Username ?? "system", dateTimeProvider.UtcNow, request.Notes);

        repository.Update(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
