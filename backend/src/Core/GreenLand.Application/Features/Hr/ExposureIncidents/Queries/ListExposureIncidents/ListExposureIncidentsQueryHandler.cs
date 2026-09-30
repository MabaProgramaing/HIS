using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureIncidents;

public sealed class ListExposureIncidentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExposureIncidentsQuery, Result<PagedResult<ExposureIncidentDto>>>
{
    public async Task<Result<PagedResult<ExposureIncidentDto>>> Handle(ListExposureIncidentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ExposureIncidents.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(i => i.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(i => i.Status == request.Status);

        if (request.ExposureType is not null)
            query = query.Where(i => i.ExposureType == request.ExposureType);

        var joined =
            from i in query
            join e in dbContext.Employees.AsNoTracking() on i.EmployeeId equals e.Id
            orderby i.IncidentDateTime descending, i.Id
            select new { i, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ExposureIncidentDto(
                x.i.Id, x.i.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber,
                x.i.ExposureType.ToString(), x.i.IncidentDateTime, x.i.Description, x.i.SourceDetails,
                x.i.ImmediateActionTaken, x.i.ReportedBy, x.i.Status.ToString(), x.i.AssessedAt, x.i.AssessmentNotes,
                x.i.ProphylaxisGiven, x.i.ProphylaxisDetails, x.i.WorkRestrictionApplied, x.i.WorkRestrictionDetails,
                x.i.WorkRestrictionStartDate, x.i.WorkRestrictionEndDate, x.i.ClearedAt, x.i.ClearedBy, x.i.ClosedAt,
                x.i.ClosureNotes, x.i.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ExposureIncidentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
