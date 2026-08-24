using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentApprovals;

public sealed class ListAttendanceAdjustmentApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAttendanceAdjustmentApprovalsQuery, Result<List<AttendanceAdjustmentApprovalDto>>>
{
    public async Task<Result<List<AttendanceAdjustmentApprovalDto>>> Handle(ListAttendanceAdjustmentApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.AttendanceAdjustmentApprovals.AsNoTracking()
            where a.AttendanceAdjustmentRequestId == request.AttendanceAdjustmentRequestId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new AttendanceAdjustmentApprovalDto(
                a.Id, a.AttendanceAdjustmentRequestId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName,
                a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
