using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Positions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Positions.Queries.GetPositionById;

public sealed class GetPositionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPositionByIdQuery, Result<PositionDto>>
{
    public async Task<Result<PositionDto>> Handle(GetPositionByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from p in dbContext.Positions.AsNoTracking()
            where p.Id == request.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            join cc in dbContext.CostCenters.AsNoTracking() on p.CostCenterId equals cc.Id into costCenters
            from cc in costCenters.DefaultIfEmpty()
            join g in dbContext.JobGrades.AsNoTracking() on p.JobGradeId equals g.Id into grades
            from g in grades.DefaultIfEmpty()
            join rp in dbContext.Positions.AsNoTracking() on p.ReportingPositionId equals rp.Id into reportingPositions
            from rp in reportingPositions.DefaultIfEmpty()
            join fm in dbContext.Positions.AsNoTracking() on p.FunctionalManagerPositionId equals fm.Id into functionalManagers
            from fm in functionalManagers.DefaultIfEmpty()
            select new PositionDto(
                p.Id, p.Code, p.JobId, j.Name, p.FacilityId, f.Name, p.OrgUnitId, u.Name,
                p.CostCenterId, cc != null ? cc.Name : null, p.JobGradeId, g != null ? g.Name : null,
                p.Fte, p.BudgetedSalary, p.EmploymentType.ToString(),
                p.ReportingPositionId, rp != null ? rp.Code : null,
                p.FunctionalManagerPositionId, fm != null ? fm.Code : null,
                p.Status.ToString(), p.IsTemporary, p.IsActingRole, p.IsBudgeted, p.IsActive, p.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PositionDto>(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
