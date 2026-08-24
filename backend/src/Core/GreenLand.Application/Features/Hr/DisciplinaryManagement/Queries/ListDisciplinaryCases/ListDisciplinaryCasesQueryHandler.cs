using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryCases;

public sealed class ListDisciplinaryCasesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDisciplinaryCasesQuery, Result<PagedResult<DisciplinaryCaseDto>>>
{
    public async Task<Result<PagedResult<DisciplinaryCaseDto>>> Handle(ListDisciplinaryCasesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DisciplinaryCases.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join i in dbContext.Employees.AsNoTracking() on c.InvestigatorId equals i.Id into investigatorJoin
            from i in investigatorJoin.DefaultIfEmpty()
            orderby c.CreatedAt descending
            select new { c, e, i };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new DisciplinaryCaseDto(
                x.c.Id,
                x.c.EmployeeId,
                x.e.Name.FirstName + " " + x.e.Name.LastName,
                x.e.EmployeeNumber,
                x.c.ReportedBy,
                x.c.IncidentDate,
                x.c.Description,
                x.c.Severity.ToString(),
                x.c.InvestigatorId,
                x.i == null ? null : x.i.Name.FirstName + " " + x.i.Name.LastName,
                x.c.Status.ToString(),
                x.c.HearingDate,
                x.c.HearingNotes,
                x.c.DecisionSummary,
                x.c.DecisionDate,
                x.c.ClosedAt,
                x.c.ClosureNotes,
                x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<DisciplinaryCaseDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
