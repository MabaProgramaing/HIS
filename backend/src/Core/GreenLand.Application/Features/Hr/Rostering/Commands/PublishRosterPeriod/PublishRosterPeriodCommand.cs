using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.PublishRosterPeriod;

public sealed record PublishRosterPeriodCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
