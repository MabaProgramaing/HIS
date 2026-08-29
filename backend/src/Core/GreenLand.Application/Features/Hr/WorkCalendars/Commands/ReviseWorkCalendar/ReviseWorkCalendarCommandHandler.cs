using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.ReviseWorkCalendar;

public sealed class ReviseWorkCalendarCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviseWorkCalendarCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseWorkCalendarCommand request, CancellationToken cancellationToken)
    {
        var previousCalendar = await unitOfWork.Repository<WorkCalendar>().GetByIdAsync(request.PreviousCalendarId, cancellationToken);

        if (previousCalendar is null)
            return Result.Failure<Guid>(Error.NotFound("WorkCalendar.NotFound", $"Work calendar '{request.PreviousCalendarId}' was not found."));

        if (request.EffectiveFrom < DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date))
            return Result.Failure<Guid>(Error.Validation("WorkCalendar.EffectiveDateMustBeProspective", "A revised calendar's effective date cannot be in the past."));

        var revision = WorkCalendar.Create(previousCalendar.FacilityId, request.EffectiveFrom, request.WeekendDay1, request.WeekendDay2);

        await unitOfWork.Repository<WorkCalendar>().AddAsync(revision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revision.Id);
    }
}
