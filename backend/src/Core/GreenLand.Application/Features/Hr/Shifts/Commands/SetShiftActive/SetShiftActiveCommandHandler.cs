using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Shifts.Commands.SetShiftActive;

public sealed class SetShiftActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetShiftActiveCommand, Result>
{
    public async Task<Result> Handle(SetShiftActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Shift>();

        var shift = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (shift is null)
            return Result.Failure(Error.NotFound("Shift.NotFound", $"Shift '{request.Id}' was not found."));

        if (request.IsActive)
            shift.Activate();
        else
            shift.Deactivate();

        repository.Update(shift);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
