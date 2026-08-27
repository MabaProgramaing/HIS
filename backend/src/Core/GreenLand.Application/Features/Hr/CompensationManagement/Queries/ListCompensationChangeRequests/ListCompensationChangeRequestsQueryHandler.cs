using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequests;

/// <summary>
/// CurrentStage is now derived from each Pending request's running WorkflowInstance current step name,
/// batched in one follow-up query for the page rather than per-row, to avoid N+1.
/// </summary>
public sealed class ListCompensationChangeRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompensationChangeRequestsQuery, Result<PagedResult<CompensationChangeRequestDto>>>
{
    public async Task<Result<PagedResult<CompensationChangeRequestDto>>> Handle(ListCompensationChangeRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CompensationChangeRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt descending
            select new { r, EmployeeName = e.Name.FirstName + " " + e.Name.LastName };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var pendingIds = page.Where(x => x.r.Status == CompensationRequestStatus.Pending).Select(x => x.r.Id).ToList();

        var currentStepNamesByRequestId = pendingIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await (
                from wi in dbContext.WorkflowInstances.AsNoTracking()
                where wi.EntityType == "CompensationChangeRequest" && pendingIds.Contains(wi.EntityId) && wi.Status == WorkflowInstanceStatus.Running
                join sd in dbContext.WorkflowStepDefinitions.AsNoTracking() on wi.CurrentStepDefinitionId equals (Guid?)sd.Id
                select new { wi.EntityId, StepName = sd.Name })
                .ToDictionaryAsync(x => x.EntityId, x => x.StepName, cancellationToken);

        var items = page
            .Select(x => new CompensationChangeRequestDto(
                x.r.Id, x.r.EmployeeId, x.EmployeeName, x.r.ChangeType.ToString(),
                x.r.CurrentSalary, x.r.ProposedSalary, x.r.EffectiveDate, x.r.Justification, x.r.PerformanceScore,
                x.r.DepartmentBudgetAmount, x.r.Status.ToString(), currentStepNamesByRequestId.GetValueOrDefault(x.r.Id),
                x.r.RejectionReason, x.r.CancelledReason, x.r.ResultingContractId, x.r.CreatedAt))
            .ToList();

        return Result.Success(new PagedResult<CompensationChangeRequestDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
