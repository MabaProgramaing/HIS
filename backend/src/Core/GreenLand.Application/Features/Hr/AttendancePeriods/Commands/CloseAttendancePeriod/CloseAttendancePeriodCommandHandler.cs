using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CloseAttendancePeriod;

public sealed class CloseAttendancePeriodCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseAttendancePeriodCommand, Result<CloseAttendancePeriodResult>>
{
    public async Task<Result<CloseAttendancePeriodResult>> Handle(CloseAttendancePeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AttendancePeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure<CloseAttendancePeriodResult>(Error.NotFound("AttendancePeriod.NotFound", $"Attendance period '{request.Id}' was not found."));

        if (period.Status != AttendancePeriodStatus.Review)
            return Result.Failure<CloseAttendancePeriodResult>(Error.Conflict("AttendancePeriod.CannotClose", "Only an attendance period under review can be closed."));

        var unresolvedExceptionCount = await AttendancePeriodExceptionQuery.Build(dbContext, period).CountAsync(cancellationToken);

        period.Close(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new CloseAttendancePeriodResult(period.Id, unresolvedExceptionCount));
    }
}
