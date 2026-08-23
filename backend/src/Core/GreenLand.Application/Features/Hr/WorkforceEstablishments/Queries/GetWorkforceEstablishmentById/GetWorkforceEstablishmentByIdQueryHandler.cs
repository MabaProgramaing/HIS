using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceEstablishments.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Queries.GetWorkforceEstablishmentById;

public sealed class GetWorkforceEstablishmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkforceEstablishmentByIdQuery, Result<WorkforceEstablishmentDto>>
{
    public async Task<Result<WorkforceEstablishmentDto>> Handle(GetWorkforceEstablishmentByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await (
            from w in dbContext.WorkforceEstablishments.AsNoTracking()
            where w.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on w.FacilityId equals f.Id
            join u in dbContext.OrgUnits.AsNoTracking() on w.OrgUnitId equals u.Id
            join j in dbContext.Jobs.AsNoTracking() on w.JobId equals j.Id
            select new { w, FacilityName = f.Name, OrgUnitName = u.Name, JobName = j.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return Result.Failure<WorkforceEstablishmentDto>(Error.NotFound("WorkforceEstablishment.NotFound", $"Workforce establishment '{request.Id}' was not found."));

        var filledHeadcount = await dbContext.Positions.AsNoTracking()
            .CountAsync(p =>
                p.FacilityId == row.w.FacilityId && p.OrgUnitId == row.w.OrgUnitId && p.JobId == row.w.JobId
                && p.Status == PositionStatus.Filled,
                cancellationToken);

        return Result.Success(new WorkforceEstablishmentDto(
            row.w.Id, row.w.FacilityId, row.FacilityName, row.w.OrgUnitId, row.OrgUnitName, row.w.JobId, row.JobName,
            row.w.ApprovedHeadcount, filledHeadcount, row.w.BudgetedSalaryTotal, row.w.EffectiveFrom, row.w.EffectiveTo,
            row.w.IsActive, row.w.CreatedAt));
    }
}
