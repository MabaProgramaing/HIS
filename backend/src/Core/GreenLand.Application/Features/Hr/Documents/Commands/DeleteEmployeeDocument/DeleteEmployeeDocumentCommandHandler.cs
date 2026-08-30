using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LegalHolds;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Documents.Commands.DeleteEmployeeDocument;

public sealed class DeleteEmployeeDocumentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeleteEmployeeDocumentCommand, Result>
{
    public async Task<Result> Handle(DeleteEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeDocument>();

        var document = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (document is null)
            return Result.Failure(Error.NotFound("Document.NotFound", $"Document '{request.Id}' was not found."));

        if (await LegalHoldGuard.IsUnderHoldAsync(dbContext, document.EmployeeId, cancellationToken))
            return Result.Failure(Error.Conflict("Document.UnderLegalHold", "This employee's records are under an active legal hold and cannot be deleted."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
