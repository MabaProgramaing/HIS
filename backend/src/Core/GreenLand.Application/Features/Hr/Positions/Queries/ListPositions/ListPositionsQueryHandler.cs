using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Positions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Positions.Queries.ListPositions;

public sealed class ListPositionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPositionsQuery, Result<PagedResult<PositionDto>>>
{
    public async Task<Result<PagedResult<PositionDto>>> Handle(ListPositionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Positions.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(p => p.FacilityId == request.FacilityId);

        if (request.OrgUnitId is not null)
            query = query.Where(p => p.OrgUnitId == request.OrgUnitId);

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(p => p.Code.Contains(search));
        }

        var projected =
            from p in query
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
            orderby p.Code, p.Id
            select new PositionDto(
                p.Id, p.Code, p.JobId, j.Name, p.FacilityId, f.Name, p.OrgUnitId, u.Name,
                p.CostCenterId, cc != null ? cc.Name : null, p.JobGradeId, g != null ? g.Name : null,
                p.Fte, p.BudgetedSalary, p.EmploymentType.ToString(),
                p.ReportingPositionId, rp != null ? rp.Code : null,
                p.FunctionalManagerPositionId, fm != null ? fm.Code : null,
                p.Status.ToString(), p.IsTemporary, p.IsActingRole, p.IsBudgeted, p.IsActive, p.CreatedAt);

        var totalCount = await projected.CountAsync(cancellationToken);

        var items = await projected
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PositionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
