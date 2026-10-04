using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Queries.ListDisciplinaryCases;

/// <summary>Masks Description/HearingNotes/DecisionSummary/ClosureNotes (spec §204) unless the caller holds
/// <c>hr:disciplinary:case-notes:read</c>; see <see cref="GetDisciplinaryCaseById.GetDisciplinaryCaseByIdQueryHandler"/>
/// for the same treatment on a single case.</summary>
public sealed class ListDisciplinaryCasesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IAuditService auditService)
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
            orderby c.CreatedAt descending, c.Id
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

        if (!currentUser.HasPermission(DisciplinaryCaseDto.CaseNotesPermissionCode))
            items = items.Select(x => x.WithCaseNotesMasked()).ToList();
        else if (items.Count > 0)
        {
            await auditService.RecordAsync(
                AuditEventTypes.HrDisciplinaryCaseNotesViewed, AuditResults.Success,
                actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
                metadata: $"{{\"caseIds\":[{string.Join(",", items.Select(x => $"\"{x.Id}\""))}]}}",
                cancellationToken: cancellationToken);
        }

        return Result.Success(new PagedResult<DisciplinaryCaseDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
