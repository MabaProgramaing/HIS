using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ResolveDisciplinaryActionAppeal;

public sealed class ResolveDisciplinaryActionAppealCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveDisciplinaryActionAppealCommand, Result>
{
    public async Task<Result> Handle(ResolveDisciplinaryActionAppealCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.Status != DisciplinaryActionStatus.Appealed)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotAppealed", "Only an appealed action can have its appeal resolved."));

        action.ResolveAppeal(request.Outcome, request.Notes, dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
