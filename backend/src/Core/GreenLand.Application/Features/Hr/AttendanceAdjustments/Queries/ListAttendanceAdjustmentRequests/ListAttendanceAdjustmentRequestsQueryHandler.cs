using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentRequests;

public sealed class ListAttendanceAdjustmentRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAttendanceAdjustmentRequestsQuery, Result<PagedResult<AttendanceAdjustmentRequestDto>>>
{
    public async Task<Result<PagedResult<AttendanceAdjustmentRequestDto>>> Handle(
        ListAttendanceAdjustmentRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AttendanceAdjustmentRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt descending, r.Id
            select new { r, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new AttendanceAdjustmentRequestDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.AttendanceDate, x.r.AdjustmentType.ToString(),
                x.r.RequestedCheckInAt, x.r.RequestedCheckOutAt, x.r.Reason, x.r.Status.ToString(),
                x.r.CurrentStage == null ? null : x.r.CurrentStage.ToString(), x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<AttendanceAdjustmentRequestDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
