using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.GetSuccessionPlanById;

public sealed class GetSuccessionPlanByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSuccessionPlanByIdQuery, Result<SuccessionPlanDto>>
{
    public async Task<Result<SuccessionPlanDto>> Handle(GetSuccessionPlanByIdQuery request, CancellationToken cancellationToken)
    {
        var header = await (
            from p in dbContext.SuccessionPlans.AsNoTracking()
            where p.Id == request.Id
            join pos in dbContext.Positions.AsNoTracking() on p.PositionId equals pos.Id
            join e in dbContext.Employees.AsNoTracking() on p.CurrentHolderEmployeeId equals e.Id into holderJoin
            from e in holderJoin.DefaultIfEmpty()
            select new
            {
                p.Id, p.PositionId, pos.Code, p.CurrentHolderEmployeeId,
                CurrentHolderName = e == null ? null : e.Name.FirstName + " " + e.Name.LastName,
                p.RiskOfVacancy, p.Notes, p.IsActive, p.CreatedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (header is null)
            return Result.Failure<SuccessionPlanDto>(Error.NotFound("SuccessionPlan.NotFound", $"Succession plan '{request.Id}' was not found."));

        var candidates = await (
            from c in dbContext.SuccessionCandidates.AsNoTracking()
            where c.PlanId == header.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            orderby c.CreatedAt
            select new SuccessionCandidateDto(
                c.Id, c.PlanId, header.PositionId, header.Code, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName,
                c.ReadinessLevel.ToString(), c.PotentialRating.ToString(), c.RetentionRisk.ToString(), c.DevelopmentNeeds, c.CreatedAt))
            .ToListAsync(cancellationToken);

        var dto = new SuccessionPlanDto(
            header.Id, header.PositionId, header.Code, header.CurrentHolderEmployeeId, header.CurrentHolderName,
            header.RiskOfVacancy.ToString(), header.Notes, header.IsActive, header.CreatedAt, candidates);

        return Result.Success(dto);
    }
}
