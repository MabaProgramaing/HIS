using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssListPendingOvertimeApprovalsQuery : IQuery<Result<List<OvertimeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListPendingOvertimeApprovalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListPendingOvertimeApprovalsQuery, Result<List<OvertimeRequestDto>>>
{
    public async Task<Result<List<OvertimeRequestDto>>> Handle(MssListPendingOvertimeApprovalsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<OvertimeRequestDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var items = await (
            from o in dbContext.OvertimeRequests.AsNoTracking()
            where teamIds.Contains(o.EmployeeId) && o.Status == OvertimeStatus.Pending
            join e in dbContext.Employees.AsNoTracking() on o.EmployeeId equals e.Id
            join rb in dbContext.Employees.AsNoTracking() on o.RequestedByEmployeeId equals rb.Id
            join a in dbContext.Employees.AsNoTracking() on o.ApproverId equals a.Id into approvers
            from a in approvers.DefaultIfEmpty()
            orderby o.OvertimeDate descending
            select new OvertimeRequestDto(
                o.Id, o.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, o.RequestedByEmployeeId,
                rb.Name.FirstName + " " + rb.Name.LastName, o.Type.ToString(), o.OvertimeDate, o.RequestedHours,
                o.Reason, o.Status.ToString(), o.ApproverId, a != null ? a.Name.FirstName + " " + a.Name.LastName : null,
                o.ApprovalComments, o.ApprovedAt, o.ValidatedActualMinutes, o.ValidatedAt, o.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
