using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

public sealed class ApproveDisciplinaryActionByHrCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveDisciplinaryActionByHrCommand, Result>
{
    public async Task<Result> Handle(ApproveDisciplinaryActionByHrCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.Status != DisciplinaryActionStatus.Proposed)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotProposed", "Only a proposed action can receive HR approval."));

        action.ApproveByHr(request.ApprovedBy, dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
