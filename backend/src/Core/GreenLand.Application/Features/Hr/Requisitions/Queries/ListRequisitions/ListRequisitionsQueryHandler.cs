using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitions;

public sealed class ListRequisitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRequisitionsQuery, Result<PagedResult<RequisitionDto>>>
{
    public async Task<Result<PagedResult<RequisitionDto>>> Handle(ListRequisitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RecruitmentRequisitions.AsNoTracking();

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        if (request.HiringManagerId is not null)
            query = query.Where(r => r.HiringManagerId == request.HiringManagerId);

        if (request.RecruiterId is not null)
            query = query.Where(r => r.RecruiterId == request.RecruiterId);

        var joined =
            from r in query
            join p in dbContext.Positions.AsNoTracking() on r.PositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join ou in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals ou.Id
            join hm in dbContext.Employees.AsNoTracking() on r.HiringManagerId equals hm.Id
            join rec in dbContext.Employees.AsNoTracking() on r.RecruiterId equals rec.Id into recGroup
            from rec in recGroup.DefaultIfEmpty()
            join re in dbContext.Employees.AsNoTracking() on r.ReplacementEmployeeId equals re.Id into reGroup
            from re in reGroup.DefaultIfEmpty()
            orderby r.CreatedAt descending, r.Id
            select new { r, p, j, ou, hm, rec, re };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new RequisitionDto(
                x.r.Id, x.r.RequisitionNumber, x.r.PositionId, x.p.Code, x.p.JobId, x.j.Name, x.p.OrgUnitId, x.ou.Name,
                x.r.RequisitionType.ToString(), x.r.ReplacementEmployeeId, x.re == null ? null : x.re.Name.FirstName + " " + x.re.Name.LastName,
                x.r.VacancyCount, x.r.FilledCount, x.r.Justification, x.r.Budget, x.r.ExpectedSalaryMin, x.r.ExpectedSalaryMax,
                x.r.HiringManagerId, x.hm.Name.FirstName + " " + x.hm.Name.LastName, x.r.RecruiterId,
                x.rec == null ? null : x.rec.Name.FirstName + " " + x.rec.Name.LastName, x.r.Priority.ToString(),
                x.r.RequiredHireDate, x.r.RecruitmentChannel.ToString(), x.r.Status.ToString(),
                x.r.CurrentApprovalStage == null ? null : x.r.CurrentApprovalStage.ToString(), x.r.PublishedAt, x.r.ClosedAt, x.r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<RequisitionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
