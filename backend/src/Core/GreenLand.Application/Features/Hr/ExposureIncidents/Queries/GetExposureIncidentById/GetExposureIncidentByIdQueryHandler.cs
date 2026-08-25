using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.GetExposureIncidentById;

public sealed class GetExposureIncidentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetExposureIncidentByIdQuery, Result<ExposureIncidentDto>>
{
    public async Task<Result<ExposureIncidentDto>> Handle(GetExposureIncidentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from i in dbContext.ExposureIncidents.AsNoTracking()
            where i.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on i.EmployeeId equals e.Id
            select new ExposureIncidentDto(
                i.Id, i.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber,
                i.ExposureType.ToString(), i.IncidentDateTime, i.Description, i.SourceDetails,
                i.ImmediateActionTaken, i.ReportedBy, i.Status.ToString(), i.AssessedAt, i.AssessmentNotes,
                i.ProphylaxisGiven, i.ProphylaxisDetails, i.WorkRestrictionApplied, i.WorkRestrictionDetails,
                i.WorkRestrictionStartDate, i.WorkRestrictionEndDate, i.ClearedAt, i.ClearedBy, i.ClosedAt,
                i.ClosureNotes, i.CreatedAt)
            ).FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<ExposureIncidentDto>(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        return Result.Success(dto);
    }
}
