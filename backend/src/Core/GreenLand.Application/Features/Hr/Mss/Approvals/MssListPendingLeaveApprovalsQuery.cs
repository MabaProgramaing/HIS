using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssListPendingLeaveApprovalsQuery : IQuery<Result<List<LeaveRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListPendingLeaveApprovalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListPendingLeaveApprovalsQuery, Result<List<LeaveRequestDto>>>
{
    public async Task<Result<List<LeaveRequestDto>>> Handle(MssListPendingLeaveApprovalsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<LeaveRequestDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var items = await (
            from r in dbContext.LeaveRequests.AsNoTracking()
            where teamIds.Contains(r.EmployeeId) && r.Status == LeaveRequestStatus.Pending
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join lt in dbContext.LeaveTypes.AsNoTracking() on r.LeaveTypeId equals lt.Id
            orderby r.CreatedAt
            select new LeaveRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.LeaveTypeId, lt.Name,
                r.StartDate, r.EndDate, r.TotalDays, r.IsHalfDay, r.Reason, r.AttachmentDocumentId,
                r.Status.ToString(), r.CurrentStage == null ? null : r.CurrentStage.ToString(),
                r.RejectionReason, r.CancelledAt, r.CancelledReason, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
