using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolEligibleDepartment;

public sealed record AddStaffingPoolEligibleDepartmentCommand(Guid StaffingPoolId, Guid OrgUnitId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:write";
}
