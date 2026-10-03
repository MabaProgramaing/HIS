using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;

public sealed class ListLeaveRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeaveRequestsQuery, Result<PagedResult<LeaveRequestDto>>>
{
    public async Task<Result<PagedResult<LeaveRequestDto>>> Handle(ListLeaveRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LeaveRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join lt in dbContext.LeaveTypes.AsNoTracking() on r.LeaveTypeId equals lt.Id
            // Id (time-ordered Guid v7), not CreatedAt -- SQLite, used by the test fixture, cannot
            // ORDER BY DateTimeOffset columns (see WorkflowDefinitionSeeder for the same convention).
            orderby r.Id descending
            select new { r, e, lt };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new LeaveRequestDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.LeaveTypeId, x.lt.Name, x.lt.ArabicName,
                x.r.StartDate, x.r.EndDate, x.r.TotalDays, x.r.IsHalfDay, x.r.Reason, x.r.AttachmentDocumentId,
                x.r.Status.ToString(), x.r.CurrentStage == null ? null : x.r.CurrentStage.ToString(),
                x.r.RejectionReason, x.r.CancelledAt, x.r.CancelledReason, x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        // Spec §14 follow-up: same reason GetLeaveRequestByIdQueryHandler flags this -- an HR officer
        // browsing this list needs to see which requests the shared workflow platform already owns.
        var activeWorkflowLeaveRequestIds = (await LeaveWorkflowRoutingGuard.ActiveLeaveRequestSourceIds(dbContext)
                .ToListAsync(cancellationToken))
            .Select(id => Guid.TryParse(id, out var parsed) ? parsed : (Guid?)null)
            .Where(parsed => parsed.HasValue)
            .Select(parsed => parsed!.Value)
            .ToHashSet();

        var itemsWithRouting = items
            .Select(dto => activeWorkflowLeaveRequestIds.Contains(dto.Id) ? dto with { IsRoutedThroughWorkflowPlatform = true } : dto)
            .ToList();

        return Result.Success(new PagedResult<LeaveRequestDto>(itemsWithRouting, totalCount, request.PageNumber, request.PageSize));
    }
}
