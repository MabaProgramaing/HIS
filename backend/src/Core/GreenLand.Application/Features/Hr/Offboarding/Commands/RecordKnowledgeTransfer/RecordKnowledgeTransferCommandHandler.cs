using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordKnowledgeTransfer;

public sealed class RecordKnowledgeTransferCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordKnowledgeTransferCommand, Result>
{
    public async Task<Result> Handle(RecordKnowledgeTransferCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status == OffboardingCaseStatus.Closed)
            return Result.Failure(Error.Conflict("OffboardingCase.Closed", "Cannot record knowledge transfer on a closed case."));

        offboardingCase.RecordKnowledgeTransfer(request.Notes);
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
