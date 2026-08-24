using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.ValidateOvertimeRequest;

/// <summary>Spec §45's "Attendance Validation" step -- cross-checks the requested overtime against the real
/// <see cref="AttendanceRecord.OvertimeMinutes"/> the Attendance Engine (Phase 5) already computed for that day.</summary>
public sealed class ValidateOvertimeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ValidateOvertimeRequestCommand, Result>
{
    public async Task<Result> Handle(ValidateOvertimeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OvertimeRequest>();
        var overtimeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (overtimeRequest is null)
            return Result.Failure(Error.NotFound("OvertimeRequest.NotFound", $"Overtime request '{request.Id}' was not found."));

        if (overtimeRequest.Status != OvertimeStatus.Approved)
            return Result.Failure(Error.Conflict("OvertimeRequest.NotApproved", "Only an approved overtime request can be validated."));

        var attendanceRecord = await dbContext.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EmployeeId == overtimeRequest.EmployeeId && a.AttendanceDate == overtimeRequest.OvertimeDate, cancellationToken);

        if (attendanceRecord is null)
            return Result.Failure(Error.Conflict("OvertimeRequest.NoAttendanceData", "No attendance record exists yet for this date -- run attendance recalculation first."));

        overtimeRequest.ValidateAgainstAttendance(attendanceRecord.OvertimeMinutes, dateTimeProvider.UtcNow);

        repository.Update(overtimeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
