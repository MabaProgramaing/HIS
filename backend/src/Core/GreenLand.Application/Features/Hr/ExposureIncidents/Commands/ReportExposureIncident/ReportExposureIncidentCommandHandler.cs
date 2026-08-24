using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ReportExposureIncident;

public sealed class ReportExposureIncidentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReportExposureIncidentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReportExposureIncidentCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var incident = ExposureIncident.Create(
            request.EmployeeId, request.ExposureType, request.IncidentDateTime, request.Description,
            request.SourceDetails, request.ImmediateActionTaken, request.ReportedBy);

        await unitOfWork.Repository<ExposureIncident>().AddAsync(incident, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(incident.Id);
    }
}
