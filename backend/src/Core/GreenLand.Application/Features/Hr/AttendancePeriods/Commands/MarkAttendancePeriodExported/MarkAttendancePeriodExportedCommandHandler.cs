using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.MarkAttendancePeriodExported;

public sealed class MarkAttendancePeriodExportedCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkAttendancePeriodExportedCommand, Result>
{
    public async Task<Result> Handle(MarkAttendancePeriodExportedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AttendancePeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("AttendancePeriod.NotFound", $"Attendance period '{request.Id}' was not found."));

        if (period.Status != AttendancePeriodStatus.Closed)
            return Result.Failure(Error.Conflict("AttendancePeriod.CannotMarkExported", "Only a closed attendance period can be marked exported."));

        period.MarkExported(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
