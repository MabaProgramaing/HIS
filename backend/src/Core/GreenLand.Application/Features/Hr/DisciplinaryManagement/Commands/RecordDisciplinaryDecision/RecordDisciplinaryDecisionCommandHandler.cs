using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RecordDisciplinaryDecision;

public sealed class RecordDisciplinaryDecisionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordDisciplinaryDecisionCommand, Result>
{
    public async Task<Result> Handle(RecordDisciplinaryDecisionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryCase>();
        var disciplinaryCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (disciplinaryCase is null)
            return Result.Failure(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.CaseId}' was not found."));

        if (disciplinaryCase.Status != DisciplinaryCaseStatus.HearingScheduled)
            return Result.Failure(Error.Conflict("DisciplinaryCase.NoHearingScheduled", "Only a case with a scheduled hearing can have a decision recorded."));

        disciplinaryCase.RecordDecision(request.DecisionSummary, request.DecisionDate);
        repository.Update(disciplinaryCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
