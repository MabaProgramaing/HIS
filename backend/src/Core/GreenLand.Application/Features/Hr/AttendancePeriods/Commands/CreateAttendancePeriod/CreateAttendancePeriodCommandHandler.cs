using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CreateAttendancePeriod;

public sealed class CreateAttendancePeriodCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateAttendancePeriodCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAttendancePeriodCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("AttendancePeriod.InvalidFacility", "The specified facility does not exist."));

        var overlaps = await dbContext.AttendancePeriods.AsNoTracking()
            .AnyAsync(p => p.FacilityId == request.FacilityId && p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart, cancellationToken);

        if (overlaps)
            return Result.Failure<Guid>(Error.Conflict("AttendancePeriod.Overlaps", "An attendance period for this facility already covers part of this date range."));

        var period = AttendancePeriod.Create(request.FacilityId, request.PeriodStart, request.PeriodEnd);

        await unitOfWork.Repository<AttendancePeriod>().AddAsync(period, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(period.Id);
    }
}
