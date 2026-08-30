using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.RecordManualPunch;

public sealed class RecordManualPunchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordManualPunchCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordManualPunchCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var now = dateTimeProvider.UtcNow;
        var punchTimestamp = request.PunchTimestamp.ToUniversalTime();

        var transaction = RawAttendanceTransaction.Create(
            null, request.EmployeeId, punchTimestamp, request.PunchType, request.Source, request.Location, null, null, now);

        await unitOfWork.Repository<RawAttendanceTransaction>().AddAsync(transaction, cancellationToken);

        // The Attendance Engine reads punches back via a plain LINQ query against the DbContext, which
        // hits the database, not this unit of work's tracked-but-unsaved changes -- so the new punch must
        // be persisted before recalculation runs, or it would never see the punch it was just given.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var attendanceDate = await AttendanceRecalculationRunner.ResolveAttendanceDateAsync(unitOfWork, request.EmployeeId, punchTimestamp, cancellationToken);

        // The raw punch itself is always recorded (it's an immutable historical fact) -- but a closed
        // attendance period's calculated record must not silently change underneath it. The punch stays on
        // file; recalculating that day's numbers, if ever needed, goes through a real attendance adjustment
        // request instead (spec §13.5's "controlled adjustment record"). Spec §54 gap-analysis finding: this
        // skip previously left no trace anywhere -- SkippedAttendanceRecalculation is that trace now.
        if (!await AttendancePeriodGate.IsClosedAsync(unitOfWork, dbContext, request.EmployeeId, attendanceDate, cancellationToken))
        {
            var recalcResult = await AttendanceRecalculationRunner.RecalculateAsync(unitOfWork, dbContext, request.EmployeeId, attendanceDate, now, cancellationToken);

            if (recalcResult.IsFailure)
                return Result.Failure<Guid>(recalcResult.FirstError);
        }
        else
        {
            await unitOfWork.Repository<SkippedAttendanceRecalculation>().AddAsync(
                SkippedAttendanceRecalculation.Create(transaction.Id, request.EmployeeId, attendanceDate, now), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
