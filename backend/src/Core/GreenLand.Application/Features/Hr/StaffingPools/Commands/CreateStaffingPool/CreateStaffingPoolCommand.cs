using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.CreateStaffingPool;

public sealed record CreateStaffingPoolCommand(string Name, string? Description) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
