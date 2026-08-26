using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolEligibleDepartment;

public sealed record RemoveStaffingPoolEligibleDepartmentCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
