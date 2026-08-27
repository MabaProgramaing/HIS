using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;

public sealed class AcknowledgeDisciplinaryActionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeDisciplinaryActionCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeDisciplinaryActionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.IssuedAt is null)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotIssued", "Only an issued action can be acknowledged by the employee."));

        if (action.AcknowledgedAt is not null)
            return Result.Failure(Error.Conflict("DisciplinaryAction.AlreadyAcknowledged", "This action has already been acknowledged by the employee."));

        action.AcknowledgeByEmployee(request.AcknowledgedBy, dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
