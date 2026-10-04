using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalaryBands;

public sealed class ListSalaryBandsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalaryBandsQuery, Result<PagedResult<SalaryBandDto>>>
{
    public async Task<Result<PagedResult<SalaryBandDto>>> Handle(ListSalaryBandsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalaryBands.AsNoTracking();

        if (request.JobGradeId is not null)
            query = query.Where(b => b.JobGradeId == request.JobGradeId);

        if (request.FacilityId is not null)
            query = query.Where(b => b.FacilityId == request.FacilityId);

        if (request.IsActive is not null)
            query = query.Where(b => b.IsActive == request.IsActive);

        var joined =
            from b in query
            join g in dbContext.JobGrades.AsNoTracking() on b.JobGradeId equals g.Id
            join f in dbContext.Facilities.AsNoTracking() on b.FacilityId equals f.Id into facilityJoin
            from f in facilityJoin.DefaultIfEmpty()
            orderby g.Level, b.Id
            select new { b, g, f };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new SalaryBandDto(
                x.b.Id, x.b.JobGradeId, x.g.Name, x.b.FacilityId, x.f == null ? null : x.f.Name,
                x.b.MinSalary, x.b.MidSalary, x.b.MaxSalary, x.b.IsActive, x.b.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<SalaryBandDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
