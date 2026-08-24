using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Shifts.Commands.UpdateShift;

public sealed class UpdateShiftCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateShiftCommand, Result>
{
    public async Task<Result> Handle(UpdateShiftCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Shift>();

        var shift = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (shift is null)
            return Result.Failure(Error.NotFound("Shift.NotFound", $"Shift '{request.Id}' was not found."));

        shift.Update(
            request.Name,
            request.Type,
            request.StartTime,
            request.EndTime,
            request.CrossesMidnight,
            request.BreakMinutes,
            request.GracePeriodMinutes,
            request.MinimumHours,
            request.MaximumHours,
            request.NightWindowStart,
            request.NightWindowEnd,
            request.WeekendDay1,
            request.WeekendDay2);

        repository.Update(shift);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
