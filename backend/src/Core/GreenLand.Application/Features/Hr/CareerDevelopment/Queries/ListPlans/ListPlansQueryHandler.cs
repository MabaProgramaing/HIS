using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListPlans;

public sealed class ListPlansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPlansQuery, Result<PagedResult<CareerDevelopmentPlanDto>>>
{
    public async Task<Result<PagedResult<CareerDevelopmentPlanDto>>> Handle(ListPlansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CareerDevelopmentPlans.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(p => p.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        var joined =
            from p in query
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            orderby p.CreatedAt descending, p.Id
            select new
            {
                p.Id, p.EmployeeId, EmployeeName = e.Name.FirstName + " " + e.Name.LastName,
                p.CareerGoal, p.TargetPositionId, Status = p.Status.ToString(), p.Notes, p.CreatedAt
            };

        var totalCount = await joined.CountAsync(cancellationToken);

        var rows = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(x => new CareerDevelopmentPlanDto(
                x.Id, x.EmployeeId, x.EmployeeName, x.CareerGoal, x.TargetPositionId, x.Status, x.Notes, x.CreatedAt, []))
            .ToList();

        return Result.Success(new PagedResult<CareerDevelopmentPlanDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
