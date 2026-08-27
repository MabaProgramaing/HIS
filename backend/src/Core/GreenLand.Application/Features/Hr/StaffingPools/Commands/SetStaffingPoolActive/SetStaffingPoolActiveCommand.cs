using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.SetStaffingPoolActive;

public sealed record SetStaffingPoolActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
