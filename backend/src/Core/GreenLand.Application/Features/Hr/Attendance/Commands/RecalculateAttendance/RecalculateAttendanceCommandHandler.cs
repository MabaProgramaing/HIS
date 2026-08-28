using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;

/// <summary>An explicit, direct request to recompute a day's attendance -- unlike ingestion (which simply
/// skips a closed date, since the underlying punch is still legitimately recorded), asking to recalculate
/// a closed period outright is exactly the "silent change" spec §13.5 forbids, so this fails loudly instead.</summary>
public sealed class RecalculateAttendanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecalculateAttendanceCommand, Result>
{
    public async Task<Result> Handle(RecalculateAttendanceCommand request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        for (var date = request.DateFrom; date <= request.DateTo; date = date.AddDays(1))
        {
            if (await AttendancePeriodGate.IsClosedAsync(unitOfWork, dbContext, request.EmployeeId, date, cancellationToken))
            {
                return Result.Failure(Error.Conflict(
                    "Attendance.PeriodClosed", $"The attendance period covering {date:yyyy-MM-dd} is closed and cannot be recalculated directly. Use an attendance adjustment request instead."));
            }

            var result = await AttendanceRecalculationRunner.RecalculateAsync(unitOfWork, dbContext, request.EmployeeId, date, now, cancellationToken);

            if (result.IsFailure)
                return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
