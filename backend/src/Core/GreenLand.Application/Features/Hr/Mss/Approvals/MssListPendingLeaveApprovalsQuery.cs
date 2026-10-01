using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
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

        // Requests the shared workflow platform already owns an active instance for must not show up
        // here -- LeaveWorkflowRoutingGuard would refuse a direct decision on them, so surfacing an
        // Approve/Reject button MSS can no longer act on would just fail silently for the manager. They
        // belong in the manager's workflow tasks inbox instead.
        var activeWorkflowLeaveRequestIds = (await LeaveWorkflowRoutingGuard.ActiveLeaveRequestSourceIds(dbContext)
                .ToListAsync(cancellationToken))
            .Select(id => Guid.TryParse(id, out var parsed) ? parsed : (Guid?)null)
            .Where(parsed => parsed.HasValue)
            .Select(parsed => parsed!.Value)
            .ToHashSet();

        var items = await (
            from r in dbContext.LeaveRequests.AsNoTracking()
            where teamIds.Contains(r.EmployeeId) && r.Status == LeaveRequestStatus.Pending
                && !activeWorkflowLeaveRequestIds.Contains(r.Id)
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join lt in dbContext.LeaveTypes.AsNoTracking() on r.LeaveTypeId equals lt.Id
            // Id (time-ordered Guid v7), not CreatedAt -- SQLite, used by the test fixture, cannot
            // ORDER BY DateTimeOffset columns (see WorkflowDefinitionSeeder for the same convention).
            orderby r.Id
            select new LeaveRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.LeaveTypeId, lt.Name, lt.ArabicName,
                r.StartDate, r.EndDate, r.TotalDays, r.IsHalfDay, r.Reason, r.AttachmentDocumentId,
                r.Status.ToString(), r.CurrentStage == null ? null : r.CurrentStage.ToString(),
                r.RejectionReason, r.CancelledAt, r.CancelledReason, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
