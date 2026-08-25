using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievances;

public sealed class ListGrievancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGrievancesQuery, Result<PagedResult<GrievanceDto>>>
{
    public async Task<Result<PagedResult<GrievanceDto>>> Handle(ListGrievancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Grievances.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(g => g.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(g => g.Status == request.Status);

        if (request.Category is not null)
            query = query.Where(g => g.Category == request.Category);

        var joined =
            from g in query
            join e in dbContext.Employees.AsNoTracking() on g.EmployeeId equals e.Id into eJoin
            from e in eJoin.DefaultIfEmpty()
            join ae in dbContext.Employees.AsNoTracking() on g.AgainstEmployeeId equals ae.Id into aeJoin
            from ae in aeJoin.DefaultIfEmpty()
            join iv in dbContext.Employees.AsNoTracking() on g.InvestigatorId equals iv.Id into ivJoin
            from iv in ivJoin.DefaultIfEmpty()
            orderby g.CreatedAt descending
            select new { g, e, ae, iv };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new GrievanceDto(
                x.g.Id, x.g.EmployeeId, x.e == null ? null : x.e.Name.FirstName + " " + x.e.Name.LastName,
                x.g.IsAnonymous, x.g.AgainstEmployeeId, x.ae == null ? null : x.ae.Name.FirstName + " " + x.ae.Name.LastName,
                x.g.Category.ToString(), x.g.Description, x.g.FiledDate, x.g.ConfidentialityLevel.ToString(),
                x.g.InvestigatorId, x.iv == null ? null : x.iv.Name.FirstName + " " + x.iv.Name.LastName,
                x.g.SlaDueDate, x.g.Status.ToString(), x.g.EscalationReason, x.g.EscalatedAt, x.g.ResolutionOutcome,
                x.g.ResolutionNotes, x.g.ResolvedAt, x.g.DismissalReason, x.g.DismissedAt, x.g.IsAppealed,
                x.g.AppealReason, x.g.AppealFiledAt, x.g.AppealOutcome, x.g.AppealResolvedAt, x.g.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<GrievanceDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
