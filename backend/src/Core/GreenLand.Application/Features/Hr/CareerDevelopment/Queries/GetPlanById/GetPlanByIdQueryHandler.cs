using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetPlanById;

public sealed class GetPlanByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPlanByIdQuery, Result<CareerDevelopmentPlanDto>>
{
    public async Task<Result<CareerDevelopmentPlanDto>> Handle(GetPlanByIdQuery request, CancellationToken cancellationToken)
    {
        var header = await (
            from p in dbContext.CareerDevelopmentPlans.AsNoTracking()
            where p.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            select new
            {
                p.Id, p.EmployeeId, EmployeeName = e.Name.FirstName + " " + e.Name.LastName,
                p.CareerGoal, p.TargetPositionId, p.Status, p.Notes, p.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (header is null)
            return Result.Failure<CareerDevelopmentPlanDto>(Error.NotFound("CareerDevelopmentPlan.NotFound", $"Career development plan '{request.Id}' was not found."));

        var activities = await dbContext.DevelopmentActivities.AsNoTracking()
            .Where(a => a.PlanId == header.Id)
            .OrderBy(a => a.TargetDate)
            .Select(a => new DevelopmentActivityDto(
                a.Id, a.PlanId, a.Description, a.TrainingCourseId, a.TargetDate, a.Status.ToString(), a.CompletedAt, a.CreatedAt))
            .ToListAsync(cancellationToken);

        var dto = new CareerDevelopmentPlanDto(
            header.Id, header.EmployeeId, header.EmployeeName, header.CareerGoal, header.TargetPositionId,
            header.Status.ToString(), header.Notes, header.CreatedAt, activities);

        return Result.Success(dto);
    }
}
