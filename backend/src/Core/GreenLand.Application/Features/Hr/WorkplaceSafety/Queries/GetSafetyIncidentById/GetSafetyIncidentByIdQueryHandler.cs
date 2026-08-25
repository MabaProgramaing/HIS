using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkplaceSafety.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.GetSafetyIncidentById;

public sealed class GetSafetyIncidentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSafetyIncidentByIdQuery, Result<SafetyIncidentDto>>
{
    public async Task<Result<SafetyIncidentDto>> Handle(GetSafetyIncidentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from s in dbContext.SafetyIncidents.AsNoTracking()
            where s.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id
            join ou in dbContext.OrgUnits.AsNoTracking() on s.OrgUnitId equals ou.Id into ouJoin
            from ou in ouJoin.DefaultIfEmpty()
            join rb in dbContext.Employees.AsNoTracking() on s.ReportedByEmployeeId equals rb.Id
            join ie in dbContext.Employees.AsNoTracking() on s.InjuredEmployeeId equals ie.Id into ieJoin
            from ie in ieJoin.DefaultIfEmpty()
            join inv in dbContext.Employees.AsNoTracking() on s.InvestigatorId equals inv.Id into invJoin
            from inv in invJoin.DefaultIfEmpty()
            select new SafetyIncidentDto(
                s.Id, s.FacilityId, f.Name, s.OrgUnitId, ou == null ? null : ou.Name,
                s.ReportedByEmployeeId, rb.Name.FirstName + " " + rb.Name.LastName,
                s.InjuredEmployeeId, ie == null ? null : ie.Name.FirstName + " " + ie.Name.LastName,
                s.IncidentType.ToString(), s.Severity.ToString(), s.IncidentDateTime, s.Location, s.Description,
                s.LinkedExposureIncidentId, s.Status.ToString(), s.InvestigatorId,
                inv == null ? null : inv.Name.FirstName + " " + inv.Name.LastName,
                s.RootCause, s.CorrectiveActions, s.PreventiveActions, s.ActionsTakenAt, s.ReturnToWorkDate,
                s.ClosedAt, s.ClosureNotes, s.CreatedAt)
            ).FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<SafetyIncidentDto>(Error.NotFound("SafetyIncident.NotFound", $"Safety incident '{request.Id}' was not found."));

        return Result.Success(dto);
    }
}
