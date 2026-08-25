using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ReportExposureIncident;

public sealed record ReportExposureIncidentCommand(
    Guid EmployeeId,
    ExposureType ExposureType,
    DateTimeOffset IncidentDateTime,
    string Description,
    string? SourceDetails,
    string ImmediateActionTaken,
    string? ReportedBy) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
