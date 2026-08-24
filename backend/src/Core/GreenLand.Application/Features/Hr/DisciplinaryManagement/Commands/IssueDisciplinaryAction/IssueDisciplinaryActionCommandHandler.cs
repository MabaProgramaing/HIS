using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.IssueDisciplinaryAction;

public sealed class IssueDisciplinaryActionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<IssueDisciplinaryActionCommand, Result>
{
    public async Task<Result> Handle(IssueDisciplinaryActionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.Status != DisciplinaryActionStatus.HrApproved)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotHrApproved", "Only an HR-approved action can be issued."));

        action.Issue(dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
