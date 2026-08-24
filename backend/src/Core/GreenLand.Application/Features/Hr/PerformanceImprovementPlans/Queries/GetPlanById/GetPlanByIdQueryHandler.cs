using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.GetPlanById;

public sealed class GetPlanByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPlanByIdQuery, Result<PerformanceImprovementPlanDto>>
{
    public async Task<Result<PerformanceImprovementPlanDto>> Handle(GetPlanByIdQuery request, CancellationToken cancellationToken)
    {
        var header = await (
            from p in dbContext.PerformanceImprovementPlans.AsNoTracking()
            where p.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            join m in dbContext.Employees.AsNoTracking() on p.ManagerId equals m.Id
            join hr in dbContext.Employees.AsNoTracking() on p.HrRepresentativeId equals hr.Id into hrJoin
            from hr in hrJoin.DefaultIfEmpty()
            select new
            {
                p.Id,
                p.EmployeeId,
                EmployeeName = e.Name.FirstName + " " + e.Name.LastName,
                p.ManagerId,
                ManagerName = m.Name.FirstName + " " + m.Name.LastName,
                p.HrRepresentativeId,
                HrRepresentativeName = hr == null ? null : hr.Name.FirstName + " " + hr.Name.LastName,
                p.Issue,
                p.ExpectedImprovement,
                p.SupportProvided,
                p.StartDate,
                p.EndDate,
                p.Outcome,
                p.ClosedAt,
                p.ClosureNotes,
                p.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (header is null)
            return Result.Failure<PerformanceImprovementPlanDto>(Error.NotFound("PerformanceImprovementPlan.NotFound", $"Performance improvement plan '{request.Id}' was not found."));

        var objectives = await dbContext.PipObjectives.AsNoTracking()
            .Where(o => o.PlanId == request.Id)
            .OrderBy(o => o.TargetDate)
            .Select(o => new PipObjectiveDto(o.Id, o.PlanId, o.Description, o.TargetDate, o.Status.ToString(), o.CompletedAt))
            .ToListAsync(cancellationToken);

        var dto = new PerformanceImprovementPlanDto(
            header.Id, header.EmployeeId, header.EmployeeName, header.ManagerId, header.ManagerName,
            header.HrRepresentativeId, header.HrRepresentativeName, header.Issue, header.ExpectedImprovement,
            header.SupportProvided, header.StartDate, header.EndDate, header.Outcome.ToString(), header.ClosedAt,
            header.ClosureNotes, header.CreatedAt, objectives);

        return Result.Success(dto);
    }
}
