using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.ReportSafetyIncident;

public sealed record ReportSafetyIncidentCommand(
    Guid FacilityId,
    Guid? OrgUnitId,
    Guid ReportedByEmployeeId,
    Guid? InjuredEmployeeId,
    SafetyIncidentType IncidentType,
    SafetyIncidentSeverity Severity,
    DateTimeOffset IncidentDateTime,
    string? Location,
    string Description,
    Guid? LinkedExposureIncidentId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:write";
}
