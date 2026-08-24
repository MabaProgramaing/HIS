using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureFollowUpTestResult;

public sealed record RecordExposureFollowUpTestResultCommand(Guid TestId, string Result) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
