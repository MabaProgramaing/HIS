using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.CloseExposureIncident;

public sealed record CloseExposureIncidentCommand(Guid Id, string? ClosureNotes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
