using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.SetWorkCalendarActive;

public sealed class SetWorkCalendarActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetWorkCalendarActiveCommand, Result>
{
    public async Task<Result> Handle(SetWorkCalendarActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkCalendar>();

        var calendar = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (calendar is null)
            return Result.Failure(Error.NotFound("WorkCalendar.NotFound", $"Work calendar '{request.Id}' was not found."));

        if (request.IsActive)
            calendar.Activate();
        else
            calendar.Deactivate();

        repository.Update(calendar);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
