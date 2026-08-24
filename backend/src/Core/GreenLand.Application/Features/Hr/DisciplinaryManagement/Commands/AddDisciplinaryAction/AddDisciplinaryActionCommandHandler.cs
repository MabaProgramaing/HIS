using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AddDisciplinaryAction;

/// <summary>
/// <see cref="DisciplinaryAction.Create"/> has no knowledge of its parent case's
/// <see cref="DisciplinaryCase.Status"/> -- this handler loads the case and prechecks a decision is on
/// record (DecisionMade) before adding an action, since a Warning/Action can only be proposed once the case
/// has a decision, the same way <c>AddPipObjectiveCommandHandler</c> prechecks its parent plan.
/// </summary>
public sealed class AddDisciplinaryActionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddDisciplinaryActionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddDisciplinaryActionCommand request, CancellationToken cancellationToken)
    {
        var disciplinaryCase = await unitOfWork.Repository<DisciplinaryCase>().GetByIdAsync(request.CaseId, cancellationToken);

        if (disciplinaryCase is null)
            return Result.Failure<Guid>(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.CaseId}' was not found."));

        if (disciplinaryCase.Status != DisciplinaryCaseStatus.DecisionMade)
            return Result.Failure<Guid>(Error.Conflict("DisciplinaryCase.NoDecisionRecorded", "An action can only be proposed once a decision has been recorded for the case."));

        var action = DisciplinaryAction.Create(
            request.CaseId, request.ActionType, request.Description, request.SuspensionStartDate, request.SuspensionEndDate);

        await unitOfWork.Repository<DisciplinaryAction>().AddAsync(action, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(action.Id);
    }
}
