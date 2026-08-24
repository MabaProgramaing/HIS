using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.GetAttendanceAdjustmentRequestById;

public sealed class GetAttendanceAdjustmentRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAttendanceAdjustmentRequestByIdQuery, Result<AttendanceAdjustmentRequestDto>>
{
    public async Task<Result<AttendanceAdjustmentRequestDto>> Handle(GetAttendanceAdjustmentRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.AttendanceAdjustmentRequests.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            select new AttendanceAdjustmentRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.AttendanceDate, r.AdjustmentType.ToString(),
                r.RequestedCheckInAt, r.RequestedCheckOutAt, r.Reason, r.Status.ToString(),
                r.CurrentStage == null ? null : r.CurrentStage.ToString(), r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<AttendanceAdjustmentRequestDto>(Error.NotFound("AttendanceAdjustmentRequest.NotFound", $"Attendance adjustment request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
