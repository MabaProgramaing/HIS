using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Compensation;

public sealed record MssListPendingSalaryReviewsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CompensationChangeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListPendingSalaryReviewsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListPendingSalaryReviewsQuery, Result<PagedResult<CompensationChangeRequestDto>>>
{
    public async Task<Result<PagedResult<CompensationChangeRequestDto>>> Handle(MssListPendingSalaryReviewsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<CompensationChangeRequestDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var joined =
            from r in dbContext.CompensationChangeRequests.AsNoTracking()
            where teamIds.Contains(r.EmployeeId)
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.CreatedAt descending
            select new { r, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var page = await joined
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var pendingIds = page.Where(x => x.r.Status == CompensationRequestStatus.Pending).Select(x => x.r.Id).ToList();

        // CurrentStage is now derived from each Pending request's running WorkflowInstance current step
        // name -- the generic engine owns step progression, this module no longer stores its own stage enum.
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
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.ChangeType.ToString(),
                x.r.CurrentSalary, x.r.ProposedSalary, x.r.EffectiveDate, x.r.Justification, x.r.PerformanceScore,
                x.r.DepartmentBudgetAmount, x.r.Status.ToString(), currentStepNamesByRequestId.GetValueOrDefault(x.r.Id),
                x.r.RejectionReason, x.r.CancelledReason, x.r.ResultingContractId, x.r.CreatedAt))
            .ToList();

        return Result.Success(new PagedResult<CompensationChangeRequestDto>(items, totalCount, pageNumber, pageSize));
    }
}
