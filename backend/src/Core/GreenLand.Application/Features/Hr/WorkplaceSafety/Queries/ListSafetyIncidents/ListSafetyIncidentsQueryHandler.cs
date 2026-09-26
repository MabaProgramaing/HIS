using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkplaceSafety.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.ListSafetyIncidents;

public sealed class ListSafetyIncidentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSafetyIncidentsQuery, Result<PagedResult<SafetyIncidentDto>>>
{
    public async Task<Result<PagedResult<SafetyIncidentDto>>> Handle(ListSafetyIncidentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SafetyIncidents.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(s => s.FacilityId == request.FacilityId);

        if (request.Status is not null)
            query = query.Where(s => s.Status == request.Status);

        if (request.IncidentType is not null)
            query = query.Where(s => s.IncidentType == request.IncidentType);

        var joined =
            from s in query
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id
            join ou in dbContext.OrgUnits.AsNoTracking() on s.OrgUnitId equals ou.Id into ouJoin
            from ou in ouJoin.DefaultIfEmpty()
            join rb in dbContext.Employees.AsNoTracking() on s.ReportedByEmployeeId equals rb.Id
            join ie in dbContext.Employees.AsNoTracking() on s.InjuredEmployeeId equals ie.Id into ieJoin
            from ie in ieJoin.DefaultIfEmpty()
            join inv in dbContext.Employees.AsNoTracking() on s.InvestigatorId equals inv.Id into invJoin
            from inv in invJoin.DefaultIfEmpty()
            orderby s.IncidentDateTime descending, s.Id
            select new { s, f, ou, rb, ie, inv };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new SafetyIncidentDto(
                x.s.Id, x.s.FacilityId, x.f.Name, x.s.OrgUnitId, x.ou == null ? null : x.ou.Name,
                x.s.ReportedByEmployeeId, x.rb.Name.FirstName + " " + x.rb.Name.LastName,
                x.s.InjuredEmployeeId, x.ie == null ? null : x.ie.Name.FirstName + " " + x.ie.Name.LastName,
                x.s.IncidentType.ToString(), x.s.Severity.ToString(), x.s.IncidentDateTime, x.s.Location, x.s.Description,
                x.s.LinkedExposureIncidentId, x.s.Status.ToString(), x.s.InvestigatorId,
                x.inv == null ? null : x.inv.Name.FirstName + " " + x.inv.Name.LastName,
                x.s.RootCause, x.s.CorrectiveActions, x.s.PreventiveActions, x.s.ActionsTakenAt, x.s.ReturnToWorkDate,
                x.s.ClosedAt, x.s.ClosureNotes, x.s.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<SafetyIncidentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
