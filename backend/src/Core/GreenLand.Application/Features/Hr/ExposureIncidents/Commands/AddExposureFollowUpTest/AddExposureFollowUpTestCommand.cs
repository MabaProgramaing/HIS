using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.AddExposureFollowUpTest;

public sealed record AddExposureFollowUpTestCommand(Guid ExposureIncidentId, string TestType, DateOnly TestDate, string? Notes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
