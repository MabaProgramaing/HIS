using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.GetCycleById;

public sealed class GetCycleByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCycleByIdQuery, Result<PerformanceReviewCycleDto>>
{
    public async Task<Result<PerformanceReviewCycleDto>> Handle(GetCycleByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.PerformanceReviewCycles.AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new PerformanceReviewCycleDto(
                c.Id, c.Name, c.StartDate, c.EndDate, c.Status.ToString(),
                c.GoalsWeight, c.CompetenciesWeight, c.BehaviorWeight, c.AttendanceWeight, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PerformanceReviewCycleDto>(Error.NotFound("PerformanceReviewCycle.NotFound", $"Performance review cycle '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
