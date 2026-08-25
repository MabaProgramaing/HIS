using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.RejectDisciplinaryActionByHr;

public sealed class RejectDisciplinaryActionByHrCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RejectDisciplinaryActionByHrCommand, Result>
{
    public async Task<Result> Handle(RejectDisciplinaryActionByHrCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.Status != DisciplinaryActionStatus.Proposed)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotProposed", "Only a proposed action can be rejected by HR."));

        action.RejectByHr(request.Reason);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
