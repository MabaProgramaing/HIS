using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.CreateWorkCalendar;

public sealed class CreateWorkCalendarCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkCalendarCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkCalendarCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking()
                .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("WorkCalendar.InvalidFacility", "The specified facility does not exist."));
        }

        var duplicateExists = await dbContext.WorkCalendars.AsNoTracking()
            .AnyAsync(c => c.FacilityId == request.FacilityId && c.IsActive, cancellationToken);

        if (duplicateExists)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "WorkCalendar.AlreadyExists",
                request.FacilityId is null
                    ? "An active company-wide work calendar already exists."
                    : "An active work calendar already exists for this facility."));
        }

        var calendar = WorkCalendar.Create(request.FacilityId, request.EffectiveFrom, request.WeekendDay1, request.WeekendDay2);

        await unitOfWork.Repository<WorkCalendar>().AddAsync(calendar, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(calendar.Id);
    }
}
