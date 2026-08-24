using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterPeriod;

public sealed record CreateRosterPeriodCommand(Guid OrgUnitId, DateOnly PeriodStart, DateOnly PeriodEnd) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
