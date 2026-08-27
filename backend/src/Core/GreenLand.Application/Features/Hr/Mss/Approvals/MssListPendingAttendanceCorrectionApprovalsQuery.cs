using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssListPendingAttendanceCorrectionApprovalsQuery : IQuery<Result<List<AttendanceAdjustmentRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListPendingAttendanceCorrectionApprovalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListPendingAttendanceCorrectionApprovalsQuery, Result<List<AttendanceAdjustmentRequestDto>>>
{
    public async Task<Result<List<AttendanceAdjustmentRequestDto>>> Handle(
        MssListPendingAttendanceCorrectionApprovalsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<AttendanceAdjustmentRequestDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var items = await (
            from r in dbContext.AttendanceAdjustmentRequests.AsNoTracking()
            where teamIds.Contains(r.EmployeeId) && r.Status == AttendanceAdjustmentStatus.Pending
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt
            select new AttendanceAdjustmentRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.AttendanceDate, r.AdjustmentType.ToString(),
                r.RequestedCheckInAt, r.RequestedCheckOutAt, r.Reason, r.Status.ToString(),
                r.CurrentStage == null ? null : r.CurrentStage.ToString(), r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
