using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;

public sealed class RecalculateAttendanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecalculateAttendanceCommand, Result>
{
    public async Task<Result> Handle(RecalculateAttendanceCommand request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        for (var date = request.DateFrom; date <= request.DateTo; date = date.AddDays(1))
        {
            var result = await AttendanceRecalculationRunner.RecalculateAsync(unitOfWork, dbContext, request.EmployeeId, date, now, cancellationToken);

            if (result.IsFailure)
                return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
