using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequestApprovals;

public sealed class ListLeaveRequestApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeaveRequestApprovalsQuery, Result<List<LeaveRequestApprovalDto>>>
{
    public async Task<Result<List<LeaveRequestApprovalDto>>> Handle(ListLeaveRequestApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.LeaveRequestApprovals.AsNoTracking()
            where a.LeaveRequestId == request.LeaveRequestId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new LeaveRequestApprovalDto(
                a.Id, a.LeaveRequestId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName,
                a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
