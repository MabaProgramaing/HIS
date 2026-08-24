using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequests;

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
            select new { r, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CompensationChangeRequestDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.ChangeType.ToString(),
                x.r.CurrentSalary, x.r.ProposedSalary, x.r.EffectiveDate, x.r.Justification, x.r.PerformanceScore,
                x.r.DepartmentBudgetAmount, x.r.Status.ToString(), x.r.CurrentStage == null ? null : x.r.CurrentStage.ToString(),
                x.r.RejectionReason, x.r.CancelledReason, x.r.ResultingContractId, x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CompensationChangeRequestDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
