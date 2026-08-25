using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CloseCycle;

public sealed record CloseCycleCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
