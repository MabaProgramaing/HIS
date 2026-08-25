using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ClearExposureForDuty;

public sealed record ClearExposureForDutyCommand(Guid Id, string ClearedBy) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:write";
}
