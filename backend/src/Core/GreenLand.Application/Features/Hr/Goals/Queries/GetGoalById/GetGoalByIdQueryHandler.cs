using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Goals.Queries.GetGoalById;

public sealed class GetGoalByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetGoalByIdQuery, Result<PerformanceGoalDto>>
{
    public async Task<Result<PerformanceGoalDto>> Handle(GetGoalByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from g in dbContext.PerformanceGoals.AsNoTracking()
            where g.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on g.EmployeeId equals e.Id
            select new PerformanceGoalDto(
                g.Id, g.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, g.CycleId, g.Level.ToString(),
                g.Description, g.Measurement, g.Target, g.Baseline, g.Weight, g.DueDate, g.Status.ToString(),
                g.ProgressPercent, g.LatestEvidence, g.ManagerRating, g.EmployeeRating, g.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PerformanceGoalDto>(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
