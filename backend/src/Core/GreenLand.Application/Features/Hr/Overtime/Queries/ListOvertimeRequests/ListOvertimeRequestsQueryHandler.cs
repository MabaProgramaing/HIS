using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Overtime.Queries.ListOvertimeRequests;

public sealed class ListOvertimeRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOvertimeRequestsQuery, Result<List<OvertimeRequestDto>>>
{
    public async Task<Result<List<OvertimeRequestDto>>> Handle(ListOvertimeRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OvertimeRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(o => o.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(o => o.Status == request.Status);

        var items = await (
            from o in query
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
