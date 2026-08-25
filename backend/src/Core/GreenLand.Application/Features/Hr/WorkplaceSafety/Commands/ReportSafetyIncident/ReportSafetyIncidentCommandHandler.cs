using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.ReportSafetyIncident;

public sealed class ReportSafetyIncidentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReportSafetyIncidentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReportSafetyIncidentCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ReportedByEmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.ReportedByEmployeeId}' was not found."));

        if (request.LinkedExposureIncidentId is not null && request.IncidentType != SafetyIncidentType.ExposureIncident)
            return Result.Failure<Guid>(Error.Validation("SafetyIncident.InvalidLinkedExposureIncident", "A linked exposure incident only applies to the ExposureIncident incident type."));

        var incident = SafetyIncident.Create(
            request.FacilityId, request.OrgUnitId, request.ReportedByEmployeeId, request.InjuredEmployeeId,
            request.IncidentType, request.Severity, request.IncidentDateTime, request.Location, request.Description,
            request.LinkedExposureIncidentId);

        await unitOfWork.Repository<SafetyIncident>().AddAsync(incident, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(incident.Id);
    }
}
