using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.DeleteCandidateDocument;

public sealed class DeleteCandidateDocumentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteCandidateDocumentCommand, Result>
{
    public async Task<Result> Handle(DeleteCandidateDocumentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CandidateDocument>();

        var document = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (document is null)
            return Result.Failure(Error.NotFound("CandidateDocument.NotFound", $"Document '{request.Id}' was not found."));

        await repository.SoftDeleteAsync(request.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
